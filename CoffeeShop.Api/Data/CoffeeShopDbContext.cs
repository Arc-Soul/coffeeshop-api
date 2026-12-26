using CoffeeShop.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CoffeeShop.Api.Data;

public class CoffeeShopDbContext(DbContextOptions<CoffeeShopDbContext> options) : DbContext(options)
{
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();

    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MenuItem>(entity =>
        {
            entity.Property(m => m.Name).HasMaxLength(50).IsRequired();
            entity.Property(m => m.Price).HasPrecision(10, 2);

            // 初始菜單資料：執行 migration 時一起寫入
            entity.HasData(
                new MenuItem { Id = 1, Name = "美式咖啡", Price = 80m },
                new MenuItem { Id = 2, Name = "拿鐵", Price = 120m },
                new MenuItem { Id = 3, Name = "摩卡", Price = 130m },
                new MenuItem { Id = 4, Name = "焦糖瑪奇朵", Price = 160m },
                new MenuItem { Id = 5, Name = "抹茶拿鐵", Price = 100m });
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.Property(o => o.UnitPrice).HasPrecision(10, 2);
            entity.Property(o => o.TotalPrice).HasPrecision(10, 2);

            // 外鍵；Restrict = 還有訂單在用的品項不能刪（等同第 1 階段遇過的 Msg 547）
            // EF Core 會自動幫外鍵欄位 MenuItemId 建索引
            entity.HasOne(o => o.MenuItem)
                  .WithMany()
                  .HasForeignKey(o => o.MenuItemId)
                  .OnDelete(DeleteBehavior.Restrict);

            // 第 8 階段：依時間區間查訂單用的覆蓋索引
            // - 鍵是 CreatedAt：能直接跳到那段時間，而且已經照時間排好（ORDER BY 不用再排序）
            // - INCLUDE 其他欄位：查詢需要的值索引裡都有，不用回主表（Key Lookup）
            // - 不把 IsVip 放進鍵：API 的 isVip 可以不傳，放第一個會讓「不篩 VIP」的查詢用不到
            entity.HasIndex(o => o.CreatedAt)
                  .IncludeProperties(o => new
                  {
                      o.MenuItemId, o.Quantity, o.IsVip,
                      o.UnitPrice, o.TotalPrice, o.EarnedPoints,
                  });
        });
    }
}
