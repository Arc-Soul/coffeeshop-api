using CoffeeShop.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;
using Testcontainers.Redis;

namespace CoffeeShop.IntegrationTests;

/// <summary>
/// 測試用的 API：
/// 1. 用 Testcontainers 開全新的 SQL Server 和 Redis 容器（跟 sqldev 無關，測完自動刪除）
/// 2. 用 WebApplicationFactory 在記憶體裡啟動整個 API，連線字串改指向這兩個容器
/// </summary>
public class CoffeeShopApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // 用跟 sqldev 一樣的 image，本機已經有了，不用重新下載
    private readonly MsSqlContainer _db =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    private readonly RedisContainer _redis =
        new RedisBuilder("redis:7.4").Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // 不用 Development：這樣就不會讀到 user-secrets 裡指向 sqldev 的連線字串
        builder.UseEnvironment("Testing");

        // 連線字串改成測試容器的
        builder.UseSetting("ConnectionStrings:CoffeeShop", _db.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", _redis.GetConnectionString());
    }

    // 所有測試開始前：同時啟動兩個容器 → 跑 Migration 建資料表與菜單
    public async Task InitializeAsync()
    {
        await Task.WhenAll(_db.StartAsync(), _redis.StartAsync());

        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CoffeeShopDbContext>();
        await dbContext.Database.MigrateAsync();
    }

    // 所有測試結束後：刪掉容器
    async Task IAsyncLifetime.DisposeAsync()
    {
        await _db.DisposeAsync();
        await _redis.DisposeAsync();
        await base.DisposeAsync();
    }
}
