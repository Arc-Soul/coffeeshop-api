using CoffeeShop.Api.Services;

namespace CoffeeShop.UnitTests;

public class CalculateTotalTests
{
    [Fact]
    public void CalculateTotal_Vip買1杯100元_應付80元()
    {
        // Arrange 準備
        decimal unitPrice = 100m;
        int quantity = 1;
        bool isVip = true;

        // Act 執行
        decimal total = OrderService.CalculateTotal(unitPrice, quantity, isVip);

        // Assert 驗證
        Assert.Equal(80m, total);
    }

    [Fact]
    public void CalculateTotal_非Vip_不打折()
    {
        decimal total = OrderService.CalculateTotal(100m, 1, isVip: false);

        Assert.Equal(100m, total);
    }

    // 捨入：.5 一律進位（AwayFromZero）
    // 刻意選 10.50：銀行家捨入會變 10，AwayFromZero 才是 11，兩種寫法結果不同才測得出差別
    [Fact]
    public void CalculateTotal_非Vip單價10點50_四捨五入為11()
    {
        decimal total = OrderService.CalculateTotal(10.50m, 1, isVip: false);

        Assert.Equal(11m, total);
    }

    // 未滿 .5 要捨去：抓「無條件進位（Math.Ceiling）」這種錯，10.50 那個測試抓不到
    [Fact]
    public void CalculateTotal_非Vip單價10點49_捨去為10()
    {
        decimal total = OrderService.CalculateTotal(10.49m, 1, isVip: false);

        Assert.Equal(10m, total);
    }

    // 多杯：先乘數量，VIP 再打折
    [Theory]
    [InlineData(80, 2, false, 160)]   // 美式 2 杯（對應資料庫訂單 Id 2）
    [InlineData(120, 3, true, 288)]   // 拿鐵 3 杯 VIP（對應資料庫訂單 Id 1）
    [InlineData(160, 10, true, 1280)] // 上限 10 杯 VIP
    public void CalculateTotal_多杯_金額正確(int unitPrice, int quantity, bool isVip, int expected)
    {
        decimal total = OrderService.CalculateTotal(unitPrice, quantity, isVip);

        Assert.Equal(expected, total);
    }
}
