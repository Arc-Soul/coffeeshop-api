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
}
