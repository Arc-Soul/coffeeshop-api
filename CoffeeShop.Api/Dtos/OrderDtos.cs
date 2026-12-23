namespace CoffeeShop.Api.Dtos;

// DTO（Data Transfer Object）：API 對外收送的資料格式，和資料庫的 Model 分開，
// 這樣改資料表時不會不小心改到 API 的格式，也不會把不該公開的欄位送出去。

public record MenuItemResponse(int Id, string Name, decimal Price);

public record CreateOrderRequest(int MenuItemId, int Quantity, bool IsVip);

public record OrderResponse(
    int Id,
    int MenuItemId,
    string MenuItemName,
    int Quantity,
    bool IsVip,
    decimal UnitPrice,
    decimal TotalPrice,
    int EarnedPoints,
    DateTime CreatedAt);
