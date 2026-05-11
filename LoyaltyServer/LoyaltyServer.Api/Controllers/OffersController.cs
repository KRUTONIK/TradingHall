using System.Security.Claims;
using LoyaltyServer.Application.Common.Security;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoyaltyServer.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/offers")]
public sealed class OffersController : ControllerBase
{
    private readonly OfferService _offerService;

    public OffersController(OfferService offerService)
    {
        _offerService = offerService;
    }

    [Authorize(Roles = AppRoles.Manager)]
    [HttpPost]
    public async Task<ActionResult<OfferDto>> Create([FromBody] CreateOfferRequest request, CancellationToken cancellationToken)
        => Ok(await _offerService.CreateAsync(request, Actor(), Role(), cancellationToken));

    [Authorize(Roles = AppRoles.Manager)]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<OfferDto>> Update(int id, [FromBody] CreateOfferRequest request, CancellationToken cancellationToken)
        => Ok(await _offerService.UpdateAsync(id, request, Actor(), Role(), cancellationToken));

    [Authorize(Roles = AppRoles.Manager)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await _offerService.ArchiveAsync(id, Actor(), Role(), cancellationToken);
        return Ok(new { status = "Archived" });
    }

    [Authorize(Roles = AppRoles.Manager)]
    [HttpGet("catalog")]
    public async Task<IActionResult> Catalog(CancellationToken cancellationToken)
        => Ok(await _offerService.GetCatalogAsync(cancellationToken));

    [HttpGet("active/{phone}")]
    public async Task<IActionResult> Active(string phone, CancellationToken cancellationToken)
    {
        if (User.IsInRole(AppRoles.Client))
        {
            var currentPhone = User.FindFirstValue("phone");
            if (!string.Equals(currentPhone, phone, StringComparison.Ordinal))
            {
                return Forbid();
            }
        }

        return Ok(await _offerService.GetActiveForCustomerAsync(phone, cancellationToken));
    }

    private string Actor() => User.FindFirstValue("cashier_id") ?? User.FindFirstValue("customer_id") ?? User.FindFirstValue("phone") ?? User.FindFirstValue("login") ?? "unknown";
    private string Role() => User.FindFirst(ClaimTypes.Role)?.Value ?? "Unknown";
}
