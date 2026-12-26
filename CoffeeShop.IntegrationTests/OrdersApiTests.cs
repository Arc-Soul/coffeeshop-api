using System.Net;
using System.Net.Http.Json;
using CoffeeShop.Api.Dtos;

namespace CoffeeShop.IntegrationTests;

// IClassFixture：這個類別的所有測試共用同一個 Factory（同一個容器），不用每個測試都重開
public class OrdersApiTests(CoffeeShopApiFactory factory) : IClassFixture<CoffeeShopApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task GetMenu_回傳Migration建立的5個品項()
    {
        var menu = await _client.GetFromJsonAsync<List<MenuItemResponse>>("/api/menu");

        Assert.NotNull(menu);
        Assert.Equal(5, menu.Count);
    }

    [Fact]
    public async Task 回應帶有版本號Header_沒設定版本時是dev()
    {
        // 版本號在 docker build 時用 --build-arg APP_VERSION=1.1 帶進 image；測試沒有設定，應該是 dev
        var response = await _client.GetAsync("/api/menu");

        Assert.True(response.Headers.TryGetValues("X-App-Version", out var values), "回應沒有 X-App-Version header");
        Assert.Equal("dev", Assert.Single(values));
    }

    [Fact]
    public async Task 下單後查詢_資料一致()
    {
        // 下單：拿鐵（Id 2，120 元）3 杯，VIP
        var createResponse = await _client.PostAsJsonAsync(
            "/api/orders", new CreateOrderRequest(MenuItemId: 2, Quantity: 3, IsVip: true));

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<OrderResponse>();
        Assert.NotNull(created);

        // 用回傳的 Id 查詢，資料要跟下單時一樣
        var fetched = await _client.GetFromJsonAsync<OrderResponse>($"/api/orders/{created.Id}");

        Assert.NotNull(fetched);
        Assert.Equal("拿鐵", fetched.MenuItemName);
        Assert.Equal(3, fetched.Quantity);
        Assert.Equal(120m, fetched.UnitPrice);
        Assert.Equal(288m, fetched.TotalPrice);
    }

    [Fact]
    public async Task Vip下單_回傳並儲存點數()
    {
        // 拿鐵 3 杯 VIP，實付 288 元 → 2 點
        var createResponse = await _client.PostAsJsonAsync(
            "/api/orders", new CreateOrderRequest(MenuItemId: 2, Quantity: 3, IsVip: true));
        var created = await createResponse.Content.ReadFromJsonAsync<OrderResponse>();

        Assert.NotNull(created);
        Assert.Equal(2, created.EarnedPoints);

        // 重新查詢：確認點數真的存進資料庫，不只是回應裡算出來
        var fetched = await _client.GetFromJsonAsync<OrderResponse>($"/api/orders/{created.Id}");

        Assert.NotNull(fetched);
        Assert.Equal(2, fetched.EarnedPoints);
    }

    [Fact]
    public async Task 下單超過10杯_回傳400()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/orders", new CreateOrderRequest(MenuItemId: 1, Quantity: 11, IsVip: false));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task 下單品項不存在_回傳404()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/orders", new CreateOrderRequest(MenuItemId: 99, Quantity: 1, IsVip: false));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task 查詢不存在的訂單_回傳404()
    {
        var response = await _client.GetAsync("/api/orders/99999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ===== 第 8 階段：依時間區間查訂單 =====

    /// <summary>時間一律用 UTC、不帶時區字尾，避免本機（+8）和 CI（UTC）解讀不同。</summary>
    private static string Utc(DateTime time) => time.ToString("yyyy-MM-ddTHH:mm:ss");

    [Fact]
    public async Task 依時間區間查VIP訂單_只回傳區間內的VIP訂單()
    {
        // 先下兩筆：一筆 VIP、一筆非 VIP（時間都是「現在」）
        var vip = await (await _client.PostAsJsonAsync(
            "/api/orders", new CreateOrderRequest(MenuItemId: 1, Quantity: 1, IsVip: true)))
            .Content.ReadFromJsonAsync<OrderResponse>();
        var normal = await (await _client.PostAsJsonAsync(
            "/api/orders", new CreateOrderRequest(MenuItemId: 1, Quantity: 1, IsVip: false)))
            .Content.ReadFromJsonAsync<OrderResponse>();
        Assert.NotNull(vip);
        Assert.NotNull(normal);

        // 查「前後 1 小時」的 VIP 訂單
        var now = DateTime.UtcNow;
        var result = await _client.GetFromJsonAsync<List<OrderResponse>>(
            $"/api/orders?from={Utc(now.AddHours(-1))}&to={Utc(now.AddHours(1))}&isVip=true");

        // 同一個類別的其他測試也會下單，所以不比總數，只檢查：有 VIP 那筆、沒有非 VIP 那筆、全部都是 VIP
        Assert.NotNull(result);
        Assert.Contains(result, o => o.Id == vip.Id);
        Assert.DoesNotContain(result, o => o.Id == normal.Id);
        Assert.All(result, o => Assert.True(o.IsVip));
    }

    [Fact]
    public async Task 依時間區間查訂單_區間內沒有訂單_回傳空清單()
    {
        var result = await _client.GetFromJsonAsync<List<OrderResponse>>(
            "/api/orders?from=2000-01-01T00:00:00&to=2000-02-01T00:00:00");

        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Theory]
    [InlineData("/api/orders?from=2025-04-01T00:00:00&to=2025-03-01T00:00:00")] // from 晚於 to
    [InlineData("/api/orders?from=2025-03-01T00:00:00&to=2025-03-01T00:00:00")] // from 等於 to
    [InlineData("/api/orders?from=2025-03-01T00:00:00")]                        // 少了 to
    public async Task 依時間區間查訂單_參數不合理_回傳400(string url)
    {
        var response = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
