using CoffeeShop.Api.Services;

namespace CoffeeShop.UnitTests;

public class IsValidQuantityTests
{
    // 邊界值：1 和 10 剛好在範圍內，0 和 11 剛好在範圍外
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void IsValidQuantity_數量在1到10之間_回傳true(int quantity)
    {
        bool result = OrderService.IsValidQuantity(quantity);

        Assert.True(result);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(11)]
    public void IsValidQuantity_數量超出範圍_回傳false(int quantity)
    {
        bool result = OrderService.IsValidQuantity(quantity);

        Assert.False(result);
    }
}
