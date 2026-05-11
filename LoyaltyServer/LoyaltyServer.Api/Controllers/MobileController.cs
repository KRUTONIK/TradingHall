using System.Security.Claims;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Common.Security;
using LoyaltyServer.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoyaltyServer.Api.Controllers;

[ApiController]
[Authorize(Roles = AppRoles.Client)]
[Route("api/mobile")]
public sealed class MobileController : ControllerBase
{
    private readonly CustomerService _customerService;
    private readonly OfferService _offerService;

    public MobileController(CustomerService customerService, OfferService offerService)
    {
        _customerService = customerService;
        _offerService = offerService;
    }

    [HttpGet("profile")]
    public async Task<IActionResult> Profile(CancellationToken cancellationToken)
        => Ok(await _customerService.GetByPhoneAsync(CurrentPhone(), cancellationToken));

    [HttpGet("history")]
    public async Task<IActionResult> History(CancellationToken cancellationToken)
        => Ok(await _customerService.GetHistoryAsync(CurrentPhone(), cancellationToken));

    [HttpGet("offers")]
    public async Task<IActionResult> Offers(CancellationToken cancellationToken)
        => Ok(await _offerService.GetActiveForCustomerAsync(CurrentPhone(), cancellationToken));

    private string CurrentPhone()
    {
        return User.FindFirstValue("phone")
            ?? throw new UnauthorizedExceptionEx("В токене пользователя нет номера телефона.");
    }
}
