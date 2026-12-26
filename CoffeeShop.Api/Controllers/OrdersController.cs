using CoffeeShop.Api.Dtos;
using CoffeeShop.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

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

    /// <summary>
    /// 依時間區間查訂單（UTC，from 包含、to 不包含），最新的排前面，最多 100 筆。
    /// 例：/api/orders?from=2025-03-01&amp;to=2025-04-01&amp;isVip=true
    /// </summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<OrderResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SearchOrders(
        [FromQuery, BindRequired] DateTime from,   // BindRequired：沒傳就自動回 400
        [FromQuery, BindRequired] DateTime to,
        [FromQuery] bool? isVip)
    {
        if (from >= to)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, detail: "from 必須早於 to。");
        }

        return Ok(await orderService.SearchOrdersAsync(from, to, isVip));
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
