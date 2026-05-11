using LoyaltyServer.Application.Common.Security;
using LoyaltyServer.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoyaltyServer.Api.Controllers;

[ApiController]
[Authorize(Roles = AppRoles.CashierOrManager)]
[Route("api/terminal")]
public sealed class TerminalController : ControllerBase
{
    private readonly TerminalService _terminalService;

    public TerminalController(TerminalService terminalService)
    {
        _terminalService = terminalService;
    }

    [HttpGet("{phone}")]
    public async Task<IActionResult> Get(string phone, CancellationToken cancellationToken)
        => Ok(await _terminalService.GetTerminalInfoAsync(phone, cancellationToken));
}
