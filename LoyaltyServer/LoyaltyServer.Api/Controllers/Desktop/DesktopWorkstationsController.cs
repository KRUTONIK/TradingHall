using LoyaltyServer.Application.Common.Security;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoyaltyServer.Api.Controllers.Desktop;

[ApiController]
[Authorize(Roles = AppRoles.CashierOrManager)]
[Route("api/desktop/workstations")]
public sealed class DesktopWorkstationsController : ControllerBase
{
    private readonly DesktopGatewayService _desktopGatewayService;

    public DesktopWorkstationsController(DesktopGatewayService desktopGatewayService)
    {
        _desktopGatewayService = desktopGatewayService;
    }

    [HttpPost("ensure")]
    public async Task<ActionResult<EnsureWorkstationResponse>> Ensure([FromBody] EnsureWorkstationRequest request, CancellationToken cancellationToken)
        => Ok(await _desktopGatewayService.EnsureWorkstationAsync(request, AccessToken(), cancellationToken));

    private string AccessToken()
        => Request.Headers.Authorization.ToString().Replace("Bearer ", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
}
