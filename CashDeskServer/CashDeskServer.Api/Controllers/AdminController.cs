using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Admin;
using CashDeskServer.Api.State;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace CashDeskServer.Api.Controllers;

[ApiController]
[Route("api/admin")]
public sealed class AdminController : ControllerBase
{
    private readonly ILocalCashDeskStorage _storage;
    private readonly CashDeskSessionState _sessionState;
    private readonly ILogger<AdminController>? _logger;

    public AdminController(
        ILocalCashDeskStorage storage,
        CashDeskSessionState sessionState,
        ILogger<AdminController>? logger = null)
    {
        _storage = storage;
        _sessionState = sessionState;
        _logger = logger;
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

        filter.DateTo = NormalizeDateTo(filter.DateTo);
        var dateError = ValidatePeriod(filter.DateFrom, filter.DateTo);
        if (dateError is not null)
        {
            return dateError;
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

    [HttpGet("receipts")]
    public async Task<IActionResult> GetReceipts(
        [FromQuery] AdminReceiptFilter filter,
        CancellationToken cancellationToken)
    {
        var adminError = CheckAdmin();
        if (adminError is not null)
        {
            return adminError;
        }

        filter.DateTo = NormalizeDateTo(filter.DateTo);
        var dateError = ValidatePeriod(filter.DateFrom, filter.DateTo);
        if (dateError is not null)
        {
            return dateError;
        }

        var receipts = await _storage.GetAdminReceiptsAsync(filter, cancellationToken);
        _logger?.LogInformation(
            "Администратор запросил историю чеков: cashierLogin={CashierLogin}, dateFrom={DateFrom}, dateTo={DateTo}, count={Count}",
            _sessionState.CashierLogin ?? "-",
            filter.DateFrom,
            filter.DateTo,
            receipts.Count);

        return Ok(receipts);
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

        filter.DateTo = NormalizeDateTo(filter.DateTo);
        var dateError = ValidatePeriod(filter.DateFrom, filter.DateTo);
        if (dateError is not null)
        {
            return dateError;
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

        dateTo = NormalizeDateTo(dateTo);
        var dateError = ValidatePeriod(dateFrom, dateTo);
        if (dateError is not null)
        {
            return dateError;
        }

        return Ok(await _storage.GetAdminSummaryAsync(dateFrom, dateTo, cancellationToken));
    }

    private static DateTime? NormalizeDateTo(DateTime? dateTo)
    {
        if (dateTo is null)
        {
            return null;
        }

        return dateTo.Value.TimeOfDay == TimeSpan.Zero
            ? dateTo.Value.Date.AddDays(1).AddTicks(-1)
            : dateTo;
    }

    private static IActionResult? ValidatePeriod(DateTime? dateFrom, DateTime? dateTo)
    {
        if (dateFrom is not null && dateTo is not null && dateFrom.Value > dateTo.Value)
        {
            return new BadRequestObjectResult(new { error = "Дата начала не может быть больше даты окончания" });
        }

        return null;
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
