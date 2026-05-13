using TradingHallERP.Application.Common.Exceptions;
using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TradingHallERP.Api.Controllers;

[ApiController]
[Authorize(Roles = "Cashier,Manager")]
[Route("api/gift-certificates")]
public sealed class GiftCertificatesController : ControllerBase
{
    private readonly GiftCertificateService _giftCertificateService;

    public GiftCertificatesController(GiftCertificateService giftCertificateService)
    {
        _giftCertificateService = giftCertificateService;
    }

    [HttpGet("{code}")]
    public async Task<ActionResult<GiftCertificateDto>> GetByCode(
        [FromRoute] string code,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _giftCertificateService.GetByCodeAsync(code, cancellationToken));
        }
        catch (AppException ex)
        {
            return StatusCode(ex.StatusCode, new { code = ex.Code, message = ex.Message, details = ex.Details });
        }
    }

    [HttpPost("validate")]
    public async Task<ActionResult<ValidateGiftCertificateResponse>> Validate(
        [FromBody] ValidateGiftCertificateRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _giftCertificateService.ValidateAsync(request, cancellationToken));
        }
        catch (AppException ex)
        {
            return StatusCode(ex.StatusCode, new { code = ex.Code, message = ex.Message, details = ex.Details });
        }
    }

    [HttpPost("redeem")]
    public async Task<ActionResult<GiftCertificateDto>> Redeem(
        [FromBody] RedeemGiftCertificateRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _giftCertificateService.RedeemAsync(request, cancellationToken));
        }
        catch (AppException ex)
        {
            return StatusCode(ex.StatusCode, new { code = ex.Code, message = ex.Message, details = ex.Details });
        }
    }
}
