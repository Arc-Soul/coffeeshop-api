using CoffeeShop.Api.Data;
using CoffeeShop.Api.Dtos;
using CoffeeShop.Api.Models;
using Microsoft.EntityFrameworkCore;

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
public class OrderService(CoffeeShopDbContext db, TimeProvider timeProvider)
{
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

    public async Task<IReadOnlyList<MenuItemResponse>> GetMenuAsync()
    {
        return await db.MenuItems
            .AsNoTracking()
            .OrderBy(m => m.Id)
            .Select(m => new MenuItemResponse(m.Id, m.Name, m.Price))
            .ToListAsync();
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

    private static OrderResponse ToResponse(Order o, string menuItemName) =>
        new(o.Id, o.MenuItemId, menuItemName, o.Quantity, o.IsVip, o.UnitPrice, o.TotalPrice, o.EarnedPoints, o.CreatedAt);
}
