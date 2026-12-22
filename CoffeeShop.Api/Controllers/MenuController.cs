using CoffeeShop.Api.Dtos;
using CoffeeShop.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CoffeeShop.Api.Controllers;

[ApiController]
[Route("api/menu")]
public class MenuController(OrderService orderService) : ControllerBase
{
    /// <summary>取得菜單。</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MenuItemResponse>>> GetMenu()
    {
        return Ok(await orderService.GetMenuAsync());
    }
}
