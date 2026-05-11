using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Services.Audit;
using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Mvc;

namespace CashDeskServer.Api.Controllers;

[ApiController]
[Route("api/shifts")]
public sealed class ShiftController : ControllerBase
{
    private readonly CashDeskSessionState _sessionState;
    private readonly ILocalCashDeskStorage _storage;
    private readonly WorkstationCodeProvider _workstationCodeProvider;
    private readonly ICashOperationLogger _operationLogger;

    public ShiftController(
        CashDeskSessionState sessionState,
        ILocalCashDeskStorage storage,
        WorkstationCodeProvider workstationCodeProvider,
        ICashOperationLogger? operationLogger = null)
    {
        _sessionState = sessionState;
        _storage = storage;
        _workstationCodeProvider = workstationCodeProvider;
        _operationLogger = operationLogger ?? NoopCashOperationLogger.Instance;
    }

    [HttpPost("open")]
    public async Task<IActionResult> Open(CancellationToken cancellationToken)
    {
        var readinessError = CheckShiftReadiness();
        if (readinessError is not null)
        {
            return readinessError;
        }

        try
        {
            var shift = await _storage.OpenShiftAsync(
                _sessionState.CashierLogin,
                _sessionState.CashierName,
                _sessionState.WorkstationCode!,
                cancellationToken);

            await _operationLogger.LogAsync(
                "ShiftOpened",
                "Открыта смена",
                shift.ShiftId,
                details: new { shift.WorkstationCode },
                cancellationToken: cancellationToken);

            return Ok(shift);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("current")]
    public async Task<IActionResult> Current(CancellationToken cancellationToken)
    {
        var shift = await _storage.GetCurrentShiftAsync(GetWorkstationCode(), cancellationToken);
        if (shift is null)
        {
            return NotFound(new { error = "Сейчас нет открытой смены" });
        }

        return Ok(shift);
    }

    [HttpGet("last")]
    public async Task<IActionResult> Last(CancellationToken cancellationToken)
    {
        var shift = await _storage.GetLastShiftAsync(GetWorkstationCode(), cancellationToken);
        if (shift is null)
        {
            return NotFound(new { error = "Смена не найдена" });
        }

        return Ok(shift);
    }

    [HttpPost("close")]
    public async Task<IActionResult> Close(CancellationToken cancellationToken)
    {
        if (!_sessionState.IsCashierLoggedIn)
        {
            return Unauthorized(new { error = "Сначала войдите под кассиром" });
        }

        try
        {
            var result = await _storage.CloseShiftAsync(GetWorkstationCode(), cancellationToken);
            await _operationLogger.LogAsync(
                "ShiftClosed",
                "Закрыта смена",
                result.ShiftId,
                details: new { result.TotalReceipts, result.TotalAmount },
                cancellationToken: cancellationToken);

            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    private IActionResult? CheckShiftReadiness()
    {
        if (!_sessionState.IsCashierLoggedIn)
        {
            return Unauthorized(new { error = "Сначала войдите под кассиром" });
        }

        if (!_sessionState.IsWorkstationBound)
        {
            return BadRequest(new { error = "Рабочее место кассы ещё не привязано" });
        }

        return null;
    }

    private string GetWorkstationCode()
    {
        return _sessionState.WorkstationCode ?? _workstationCodeProvider.GetWorkstationCode();
    }
}
