using LoyaltyServer.Application.Common.Security;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoyaltyServer.Api.Controllers.Desktop;

[ApiController]
[Authorize(Roles = AppRoles.CashierOrManager)]
[Route("api/desktop/sales")]
public sealed class DesktopSalesController : ControllerBase
{
    private readonly DesktopGatewayService _desktopGatewayService;

    public DesktopSalesController(DesktopGatewayService desktopGatewayService)
    {
        _desktopGatewayService = desktopGatewayService;
    }

    [HttpPost("calculate")]
    public async Task<ActionResult<CalculateReceiptResult>> Calculate([FromBody] DesktopCalculateReceiptRequest request, CancellationToken cancellationToken)
        => Ok(await _desktopGatewayService.CalculateAsync(request, AccessToken(), cancellationToken));

    [HttpPost("confirm")]
    public async Task<ActionResult<WorkflowResult>> Confirm([FromBody] DesktopConfirmReceiptRequest request, CancellationToken cancellationToken)
        => Ok(await _desktopGatewayService.ConfirmAsync(request, AccessToken(), cancellationToken));

    [HttpPost("rollback")]
    public async Task<ActionResult<WorkflowResult>> Rollback([FromBody] DesktopRollbackReceiptRequest request, CancellationToken cancellationToken)
        => Ok(await _desktopGatewayService.RollbackAsync(request, AccessToken(), cancellationToken));

    [HttpGet("receipts/{receiptId:int}")]
    public async Task<ActionResult<ReceiptStatusDto>> GetReceipt(int receiptId, CancellationToken cancellationToken)
        => Ok(await _desktopGatewayService.GetReceiptAsync(receiptId, AccessToken(), cancellationToken));

    private string AccessToken()
        => Request.Headers.Authorization.ToString().Replace("Bearer ", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
}
