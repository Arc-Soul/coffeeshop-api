using CoffeeShop.Api.Dtos;
using CoffeeShop.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CoffeeShop.Api.Controllers;

/// <summary>
/// Controller 只負責 HTTP 這一層：收參數、呼叫 OrderService、把結果轉成 HTTP 狀態碼。
/// 商業規則都不寫在這裡。
/// </summary>
[ApiController]
[Route("api/orders")]
public class OrdersController(OrderService orderService) : ControllerBase
{
    /// <summary>下單。</summary>
    [HttpPost]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateOrder(CreateOrderRequest request)
    {
        var result = await orderService.CreateOrderAsync(request);

        return result.Status switch
        {
            CreateOrderStatus.Success =>
                CreatedAtAction(nameof(GetOrder), new { id = result.Order!.Id }, result.Order),
            CreateOrderStatus.InvalidQuantity =>
                Problem(statusCode: StatusCodes.Status400BadRequest, detail: result.Error),
            CreateOrderStatus.MenuItemNotFound =>
                Problem(statusCode: StatusCodes.Status404NotFound, detail: result.Error),
            _ => throw new InvalidOperationException($"未處理的狀態：{result.Status}"),
        };
    }

    /// <summary>查詢訂單。</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOrder(int id)
    {
        var order = await orderService.GetOrderAsync(id);
        return order is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, detail: $"找不到訂單 Id = {id}。")
            : Ok(order);
    }
}
