using CoffeeShop.Api.Data;
using CoffeeShop.Api.Dtos;
using CoffeeShop.Api.Models;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

namespace CoffeeShop.Api.Services;

public enum CreateOrderStatus
{
    Success,
    InvalidQuantity,
    MenuItemNotFound,
}

/// <summary>下單結果：成功時 Order 有值；失敗時 Error 說明原因。</summary>
public record CreateOrderResult(CreateOrderStatus Status, OrderResponse? Order = null, string? Error = null);

/// <summary>
/// 點餐的商業邏輯都放這裡，不寫在 Controller 裡，方便寫單元測試。
/// </summary>
public class OrderService(
    CoffeeShopDbContext db,
    TimeProvider timeProvider,
    IDistributedCache cache,
    ILogger<OrderService> logger)
{
    private const string MenuCacheKey = "menu";
    private static readonly TimeSpan MenuCacheDuration = TimeSpan.FromMinutes(10);

    public const int MinQuantity = 1;
    public const int MaxQuantity = 10;
    public const decimal VipDiscountRate = 0.8m;

    /// <summary>
    /// 計算應付金額。純計算、不碰資料庫，單元測試最好測。
    /// 規則：VIP 打 8 折；金額四捨五入到整數元（.5 一律進位，與 SQL 的 ROUND 一致）。
    /// </summary>
    public static decimal CalculateTotal(decimal unitPrice, int quantity, bool isVip)
    {
        var subtotal = unitPrice * quantity;
        var total = isVip ? subtotal * VipDiscountRate : subtotal;

        // 注意：Math.Round 預設是「銀行家捨入」(2.5 → 2)，一定要指定 AwayFromZero
        return Math.Round(total, 0, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// 會員點數：只有 VIP 累積；用打折後實付金額，每 100 元 1 點，不足 100 捨去。
    /// </summary>
    public static int CalculatePoints(decimal totalPrice, bool isVip)
    {
        if (!isVip)
        {
            return 0;
        }

        // Math.Floor：無條件捨去，199 / 100 = 1.99 → 1
        return (int)Math.Floor(totalPrice / 100m);
    }

    /// <summary>
    /// 數量是否在允許範圍內（1～10 杯）。純判斷、不碰資料庫，抽出來方便單元測試。
    /// </summary>
    public static bool IsValidQuantity(int quantity) =>
        quantity >= MinQuantity && quantity <= MaxQuantity;

    /// <summary>
    /// 取菜單（Cache-Aside）：先查快取 → 沒有才查資料庫 → 存進快取（10 分鐘後過期）。
    /// 代價：快取期間資料庫改了價格，這裡還是回傳舊的，要等過期。
    /// </summary>
    public async Task<IReadOnlyList<MenuItemResponse>> GetMenuAsync()
    {
        // 1. 先查快取
        var cached = await cache.GetStringAsync(MenuCacheKey);
        if (cached is not null)
        {
            logger.LogInformation("菜單快取命中（hit），不查資料庫");
            return JsonSerializer.Deserialize<List<MenuItemResponse>>(cached)!;
        }

        // 2. 快取沒有：查資料庫
        logger.LogInformation("菜單快取未命中（miss），查資料庫");
        var menu = await db.MenuItems
            .AsNoTracking()
            .OrderBy(m => m.Id)
            .Select(m => new MenuItemResponse(m.Id, m.Name, m.Price))
            .ToListAsync();

        // 3. 存進快取，下次就不用查資料庫
        await cache.SetStringAsync(
            MenuCacheKey,
            JsonSerializer.Serialize(menu),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = MenuCacheDuration });

        return menu;
    }

    public async Task<CreateOrderResult> CreateOrderAsync(CreateOrderRequest request)
    {
        if (!IsValidQuantity(request.Quantity))
        {
            return new CreateOrderResult(
                CreateOrderStatus.InvalidQuantity,
                Error: $"數量必須介於 {MinQuantity} 到 {MaxQuantity} 杯之間。");
        }

        var menuItem = await db.MenuItems.FindAsync(request.MenuItemId);
        if (menuItem is null)
        {
            return new CreateOrderResult(
                CreateOrderStatus.MenuItemNotFound,
                Error: $"找不到品項 Id = {request.MenuItemId}。");
        }

        // 先算實付金額，點數用實付金額來算
        var totalPrice = CalculateTotal(menuItem.Price, request.Quantity, request.IsVip);

        var order = new Order
        {
            MenuItemId = menuItem.Id,
            Quantity = request.Quantity,
            IsVip = request.IsVip,
            UnitPrice = menuItem.Price,
            TotalPrice = totalPrice,
            EarnedPoints = CalculatePoints(totalPrice, request.IsVip),
            CreatedAt = timeProvider.GetUtcNow().UtcDateTime,
        };

        db.Orders.Add(order);
        await db.SaveChangesAsync();

        return new CreateOrderResult(CreateOrderStatus.Success, ToResponse(order, menuItem.Name));
    }

    public async Task<OrderResponse?> GetOrderAsync(int id)
    {
        return await db.Orders
            .AsNoTracking()
            .Where(o => o.Id == id)
            .Select(o => new OrderResponse(
                o.Id, o.MenuItemId, o.MenuItem.Name, o.Quantity, o.IsVip,
                o.UnitPrice, o.TotalPrice, o.EarnedPoints, o.CreatedAt))
            .FirstOrDefaultAsync();
    }

    /// <summary>依時間區間查訂單最多回傳幾筆（避免一次送出幾千筆 JSON）。</summary>
    public const int MaxSearchResults = 100;

    /// <summary>
    /// 依時間區間查訂單：from ≤ CreatedAt &lt; to（半開區間），isVip 為 null 表示不篩選。
    /// 最新的排前面，最多 <see cref="MaxSearchResults"/> 筆。時間一律是 UTC。
    /// </summary>
    public async Task<IReadOnlyList<OrderResponse>> SearchOrdersAsync(DateTime from, DateTime to, bool? isVip)
    {
        var query = db.Orders
            .AsNoTracking()
            .Where(o => o.CreatedAt >= from && o.CreatedAt < to);

        // 有傳 isVip 才多加一個條件；IQueryable 只是在「組 SQL」，還沒真的查
        if (isVip is not null)
        {
            query = query.Where(o => o.IsVip == isVip);
        }

        // 到 ToListAsync 才真的送出一句 SQL；o.MenuItem.Name 會變成 JOIN，不會每筆再查一次
        return await query
            .OrderByDescending(o => o.CreatedAt)
            .Take(MaxSearchResults)
            .Select(o => new OrderResponse(
                o.Id, o.MenuItemId, o.MenuItem.Name, o.Quantity, o.IsVip,
                o.UnitPrice, o.TotalPrice, o.EarnedPoints, o.CreatedAt))
            .ToListAsync();
    }

    private static OrderResponse ToResponse(Order o, string menuItemName) =>
        new(o.Id, o.MenuItemId, menuItemName, o.Quantity, o.IsVip, o.UnitPrice, o.TotalPrice, o.EarnedPoints, o.CreatedAt);
}
