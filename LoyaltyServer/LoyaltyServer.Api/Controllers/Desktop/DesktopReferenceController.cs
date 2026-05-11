using LoyaltyServer.Application.Common.Security;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoyaltyServer.Api.Controllers.Desktop;

[ApiController]
[Authorize(Roles = AppRoles.CashierOrManager)]
[Route("api/desktop/reference")]
public sealed class DesktopReferenceController : ControllerBase
{
    private readonly DesktopGatewayService _desktopGatewayService;

    public DesktopReferenceController(DesktopGatewayService desktopGatewayService)
    {
        _desktopGatewayService = desktopGatewayService;
    }

    [HttpGet("products")]
    public async Task<ActionResult<IReadOnlyCollection<ProductReferenceDto>>> Products(CancellationToken cancellationToken)
        => Ok(await _desktopGatewayService.GetProductsAsync(AccessToken(), cancellationToken));

    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyCollection<CategoryReferenceDto>>> Categories(CancellationToken cancellationToken)
        => Ok(await _desktopGatewayService.GetCategoriesAsync(AccessToken(), cancellationToken));

    private string AccessToken()
        => Request.Headers.Authorization.ToString().Replace("Bearer ", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
}
