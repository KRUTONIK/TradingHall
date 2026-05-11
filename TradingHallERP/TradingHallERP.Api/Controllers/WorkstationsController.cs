using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TradingHallERP.Api.Controllers;

[ApiController]
[Route("api/workstations")]
public sealed class WorkstationsController : ControllerBase
{
    private readonly WorkstationService _workstationService;
    private readonly IConfiguration _configuration;

    public WorkstationsController(WorkstationService workstationService, IConfiguration configuration)
    {
        _workstationService = workstationService;
        _configuration = configuration;
    }

    [Authorize(Roles = "Cashier,Manager")]
    [HttpPost("ensure")]
    public async Task<ActionResult<EnsureWorkstationResponse>> Ensure(
        [FromBody] EnsureWorkstationRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await _workstationService.EnsureAsync(request with { ClientType = "cashdesk" }, cancellationToken));
    }

    [AllowAnonymous]
    [HttpPost("attach-loyalty")]
    public async Task<ActionResult<EnsureWorkstationResponse>> AttachLoyalty(
        [FromBody] EnsureWorkstationRequest request,
        CancellationToken cancellationToken)
    {
        var sharedKey = Request.Headers["X-Internal-Key"].FirstOrDefault();
        if (!string.Equals(sharedKey, _configuration["InternalApi:SharedKey"], StringComparison.Ordinal))
        {
            return Unauthorized(new { code = "invalid_internal_key", message = "Некорректный внутренний ключ." });
        }

        return Ok(await _workstationService.EnsureAsync(request with { ClientType = "loyalty-module" }, cancellationToken));
    }
}
