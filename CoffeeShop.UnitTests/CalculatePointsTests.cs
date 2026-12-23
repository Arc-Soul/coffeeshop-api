using CoffeeShop.Api.Services;

namespace CoffeeShop.UnitTests;

// 規格：只有 VIP 累積點數；用打折後實付金額；每 100 元 1 點，不足 100 捨去
public class CalculatePointsTests
{
    [Theory]
    [InlineData(288, 2)]   // 拿鐵 3 杯 VIP 實付 288 → 2 點
    [InlineData(100, 1)]   // 邊界：剛好 100 → 1 點
    [InlineData(99, 0)]    // 邊界：差 1 元不到 100 → 0 點
    [InlineData(199, 1)]   // 邊界：差 1 元不到 200 → 還是 1 點（捨去，不是四捨五入）
    [InlineData(200, 2)]   // 邊界：剛好 200 → 2 點
    public void CalculatePoints_Vip_每100元1點不足捨去(int totalPrice, int expected)
    {
        int points = OrderService.CalculatePoints(totalPrice, isVip: true);

        Assert.Equal(expected, points);
    }

    [Fact]
    public void CalculatePoints_非Vip_不累積點數()
    {
        int points = OrderService.CalculatePoints(500m, isVip: false);

        Assert.Equal(0, points);
    }
}
