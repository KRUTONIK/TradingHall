using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoyaltyServer.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly AuthService _authService;

    public AuthController(AuthService authService)
    {
        _authService = authService;
    }

    [AllowAnonymous]
    [HttpPost("customers/request-code")]
    public async Task<IActionResult> RequestCustomerLoginCode([FromBody] CustomerLoginRequest request, CancellationToken cancellationToken)
        => Ok(await _authService.RequestCustomerLoginCodeAsync(request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("customers/login")]
    public async Task<ActionResult<TokenResponse>> CustomerLogin([FromBody] ConfirmCustomerLoginRequest request, CancellationToken cancellationToken)
        => Ok(await _authService.CustomerLoginByCodeAsync(request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("cashiers/login")]
    public async Task<ActionResult<TokenResponse>> CashierLogin([FromBody] CashierLoginRequest request, CancellationToken cancellationToken)
        => Ok(await _authService.CashierLoginAsync(request, cancellationToken));
}
