namespace CoffeeShop.Api.Models;

/// <summary>菜單上的一個品項（對應資料表 MenuItems）。</summary>
public class MenuItem
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>單價（新台幣）。金額一律用 decimal，不用 double。</summary>
    public decimal Price { get; set; }
}
