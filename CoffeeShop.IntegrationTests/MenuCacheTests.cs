using System.Net.Http.Json;
using CoffeeShop.Api.Data;
using CoffeeShop.Api.Dtos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;

namespace CoffeeShop.IntegrationTests;

// 菜單快取：GET /api/menu 先查 Redis，沒有才查 SQL Server
public class MenuCacheTests(CoffeeShopApiFactory factory) : IClassFixture<CoffeeShopApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task 取菜單後_Redis裡有菜單的快取()
    {
        await _client.GetAsync("/api/menu");

        var cache = factory.Services.GetRequiredService<IDistributedCache>();
        var cached = await cache.GetStringAsync("menu");

        Assert.NotNull(cached);
    }

    [Fact]
    public async Task 有快取時_資料庫改價_API還是回傳舊價格()
    {
        // 第一次取菜單：確保快取裡有資料（摩卡 Id 3，原價 130）
        await _client.GetAsync("/api/menu");

        // 繞過 API，直接改資料庫的價格
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CoffeeShopDbContext>();
            await db.MenuItems
                .Where(m => m.Id == 3)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.Price, 999m));
        }

        // 第二次取菜單：從快取拿，所以還是舊價格
        // 這證明快取有生效，也示範了快取的代價：資料可能是舊的
        var menu = await _client.GetFromJsonAsync<List<MenuItemResponse>>("/api/menu");

        Assert.NotNull(menu);
        Assert.Equal(130m, menu.Single(m => m.Id == 3).Price);
    }
}
