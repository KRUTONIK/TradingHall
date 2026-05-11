using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Admin;
using CashDeskServer.Api.State;
using Microsoft.AspNetCore.Mvc;

namespace CashDeskServer.Api.Controllers;

[ApiController]
[Route("api/admin")]
public sealed class AdminController : ControllerBase
{
    private readonly ILocalCashDeskStorage _storage;
    private readonly CashDeskSessionState _sessionState;

    public AdminController(
        ILocalCashDeskStorage storage,
        CashDeskSessionState sessionState)
    {
        _storage = storage;
        _sessionState = sessionState;
    }

    [HttpGet("shifts")]
    public async Task<IActionResult> GetShifts(
        [FromQuery] AdminShiftFilter filter,
        CancellationToken cancellationToken)
    {
        var adminError = CheckAdmin();
        if (adminError is not null)
        {
            return adminError;
        }

        return Ok(await _storage.GetShiftsAsync(filter, cancellationToken));
    }

    [HttpGet("shifts/{shiftId}")]
    public async Task<IActionResult> GetShiftDetails(
        [FromRoute] string shiftId,
        CancellationToken cancellationToken)
    {
        var adminError = CheckAdmin();
        if (adminError is not null)
        {
            return adminError;
        }

        var details = await _storage.GetShiftDetailsAsync(shiftId, cancellationToken);
        if (details is null)
        {
            return NotFound(new { error = "Смена не найдена" });
        }

        return Ok(details);
    }

    [HttpGet("shifts/{shiftId}/receipts")]
    public async Task<IActionResult> GetShiftReceipts(
        [FromRoute] string shiftId,
        CancellationToken cancellationToken)
    {
        var adminError = CheckAdmin();
        if (adminError is not null)
        {
            return adminError;
        }

        var details = await _storage.GetShiftDetailsAsync(shiftId, cancellationToken);
        if (details is null)
        {
            return NotFound(new { error = "Смена не найдена" });
        }

        return Ok(await _storage.GetReceiptsByShiftAsync(shiftId, cancellationToken));
    }

    [HttpGet("receipts/{localReceiptId}")]
    public async Task<IActionResult> GetReceiptDetails(
        [FromRoute] string localReceiptId,
        CancellationToken cancellationToken)
    {
        var adminError = CheckAdmin();
        if (adminError is not null)
        {
            return adminError;
        }

        var details = await _storage.GetReceiptDetailsAsync(localReceiptId, cancellationToken);
        if (details is null)
        {
            return NotFound(new { error = "Чек не найден" });
        }

        return Ok(details);
    }

    [HttpGet("operations")]
    public async Task<IActionResult> GetOperations(
        [FromQuery] AdminOperationFilter filter,
        CancellationToken cancellationToken)
    {
        var adminError = CheckAdmin();
        if (adminError is not null)
        {
            return adminError;
        }

        return Ok(await _storage.GetOperationLogsAsync(filter, cancellationToken));
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary(
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        CancellationToken cancellationToken)
    {
        var adminError = CheckAdmin();
        if (adminError is not null)
        {
            return adminError;
        }

        return Ok(await _storage.GetAdminSummaryAsync(dateFrom, dateTo, cancellationToken));
    }

    private IActionResult? CheckAdmin()
    {
        if (!_sessionState.IsAdmin)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new { error = "Для этого действия нужны права администратора" });
        }

        return null;
    }
}
