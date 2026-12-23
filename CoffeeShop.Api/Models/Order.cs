namespace CoffeeShop.Api.Models;

/// <summary>一筆訂單（對應資料表 Orders）。</summary>
public class Order
{
    public int Id { get; set; }

    /// <summary>外鍵：指向 MenuItems.Id。</summary>
    public int MenuItemId { get; set; }

    /// <summary>導覽屬性：EF Core 用來 JOIN 出品項資料。</summary>
    public MenuItem MenuItem { get; set; } = null!;

    public int Quantity { get; set; }

    public bool IsVip { get; set; }

    /// <summary>下單當時的單價。菜單之後漲價，舊訂單的金額也不會跟著變。</summary>
    public decimal UnitPrice { get; set; }

    /// <summary>實際應付金額（已套用 VIP 折扣與捨入規則）。</summary>
    public decimal TotalPrice { get; set; }

    /// <summary>這筆訂單累積的會員點數（只有 VIP，用實付金額每 100 元 1 點）。</summary>
    public int EarnedPoints { get; set; }

    /// <summary>下單時間（UTC）。</summary>
    public DateTime CreatedAt { get; set; }
}
