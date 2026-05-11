using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using TradingHallERP.Application.Common.Exceptions;
using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace TradingHallERP.Api.Controllers;

[ApiController]
[Route("api/internal/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly AuthService _authService;
    private readonly IConfiguration _configuration;

    public AuthController(AuthService authService, IConfiguration configuration)
    {
        _authService = authService;
        _configuration = configuration;
    }

    [HttpPost("/api/auth/cashier-login")]
    public async Task<IActionResult> PublicCashierLogin(
        [FromBody] CashierLoginRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var cashier = await _authService.LoginAsync(request, cancellationToken);
            var token = CreateCashierToken(cashier, request.Login);

            return Ok(token);
        }
        catch (AppException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message, details = ex.Details });
        }
    }

    [HttpPost("cashier-login")]
    public async Task<ActionResult<CashierAuthResult>> CashierLogin(
        [FromBody] CashierLoginRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var sharedKey = Request.Headers["X-Internal-Key"].FirstOrDefault();
            if (!string.Equals(sharedKey, _configuration["InternalApi:SharedKey"], StringComparison.Ordinal))
            {
                return Unauthorized(new { code = "invalid_internal_key", message = "Некорректный внутренний ключ." });
            }

            return Ok(await _authService.LoginAsync(request, cancellationToken));
        }
        catch (AppException ex)
        {
            return StatusCode(ex.StatusCode, new { code = ex.Code, message = ex.Message, details = ex.Details });
        }
    }

    private object CreateCashierToken(CashierAuthResult cashier, string login)
    {
        var expiresAt = DateTime.UtcNow.AddHours(8);
        var signingKey = _configuration["Jwt:SigningKey"]!;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new("cashier_id", cashier.CashierId.ToString()),
            new("login", login),
            new("name", cashier.CashierName),
            new("role", cashier.Role),
            new(ClaimTypes.Role, cashier.Role)
        };

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials);

        return new
        {
            accessToken = new JwtSecurityTokenHandler().WriteToken(token),
            expiresAt,
            role = cashier.Role,
            actorId = cashier.CashierId.ToString(),
            displayName = cashier.CashierName
        };
    }
}
