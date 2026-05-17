using System.Security.Claims;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Common.Security;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoyaltyServer.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/customers")]
public sealed class CustomersController : ControllerBase
{
    private readonly CustomerService _customerService;

    public CustomersController(CustomerService customerService)
    {
        _customerService = customerService;
    }

    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<ActionResult<CustomerDto>> Register([FromBody] CustomerRegisterRequest request, CancellationToken cancellationToken)
        => Ok(await _customerService.RegisterAsync(request, cancellationToken));

    [HttpGet("by-phone/{phone}")]
    public async Task<ActionResult<CustomerDto>> GetByPhone(string phone, CancellationToken cancellationToken)
    {
        EnsureClientCanRead(phone);
        return Ok(await _customerService.GetByPhoneAsync(phone, cancellationToken));
    }

    [HttpGet("{phone}/history")]
    public async Task<IActionResult> History(string phone, [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken cancellationToken)
    {
        EnsureClientCanRead(phone);
        return Ok(await _customerService.GetHistoryAsync(phone, NormalizeUtc(from), NormalizeUtc(to), cancellationToken));
    }

    [Authorize(Roles = AppRoles.Client + "," + AppRoles.Manager)]
    [HttpPost("change-phone/request")]
    public async Task<IActionResult> RequestPhoneChange([FromBody] RequestPhoneChangeRequest request, CancellationToken cancellationToken)
        => Ok(await _customerService.RequestPhoneChangeAsync(request, cancellationToken));

    [Authorize(Roles = AppRoles.Client + "," + AppRoles.Manager)]
    [HttpPost("change-phone/confirm")]
    public async Task<ActionResult<CustomerDto>> ConfirmPhoneChange([FromBody] ConfirmPhoneChangeRequest request, CancellationToken cancellationToken)
        => Ok(await _customerService.ConfirmPhoneChangeAsync(request, cancellationToken));

    [Authorize(Roles = AppRoles.Manager)]
    [HttpPost("adjust-balance")]
    public async Task<ActionResult<CustomerDto>> AdjustBalance([FromBody] AdjustBalanceRequest request, CancellationToken cancellationToken)
    {
        var performedBy = User.FindFirstValue("cashier_id") ?? User.FindFirstValue("customer_id") ?? User.FindFirstValue("phone") ?? User.FindFirstValue("login") ?? "unknown";
        var performedRole = User.FindFirst(ClaimTypes.Role)?.Value ?? "Unknown";
        return Ok(await _customerService.AdjustBalanceAsync(request, performedBy, performedRole, cancellationToken));
    }

    private static DateTime? NormalizeUtc(DateTime? value) => value?.ToUniversalTime();

    private void EnsureClientCanRead(string phone)
    {
        if (User.IsInRole(AppRoles.Client))
        {
            var currentPhone = User.FindFirstValue("phone");
            if (!string.Equals(currentPhone, phone, StringComparison.Ordinal))
            {
                throw new UnauthorizedExceptionEx("Нет доступа к данным другого клиента.");
            }
        }
    }
}
