using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Models.Workstation;
using CashDeskServer.Api.Services.Audit;
using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Mvc;

namespace CashDeskServer.Api.Controllers;

[ApiController]
[Route("api/workstation")]
public sealed class WorkstationController : ControllerBase
{
    private readonly ErpClient _erpClient;
    private readonly WorkstationCodeProvider _workstationCodeProvider;
    private readonly CashDeskSessionState _sessionState;
    private readonly ICashOperationLogger _operationLogger;

    public WorkstationController(
        ErpClient erpClient,
        WorkstationCodeProvider workstationCodeProvider,
        CashDeskSessionState sessionState,
        ICashOperationLogger? operationLogger = null)
    {
        _erpClient = erpClient;
        _workstationCodeProvider = workstationCodeProvider;
        _sessionState = sessionState;
        _operationLogger = operationLogger ?? NoopCashOperationLogger.Instance;
    }

    [HttpPost("ensure")]
    public async Task<IActionResult> Ensure(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_sessionState.CashierToken))
        {
            return Unauthorized(new { error = "Сначала войдите под кассиром" });
        }

        var workstationCode = _workstationCodeProvider.GetWorkstationCode();
        var payload = new EnsureWorkstationRequest(
            workstationCode,
            _workstationCodeProvider.GetMachineName(),
            "cashdesk");

        try
        {
            var result = await _erpClient.EnsureWorkstationAsync(payload, _sessionState.CashierToken, cancellationToken);
            _sessionState.SetWorkstation(workstationCode);
            await _operationLogger.LogAsync(
                "WorkstationEnsure",
                "Рабочее место кассы проверено",
                details: new { workstationCode, result.IsReady },
                cancellationToken: cancellationToken);

            return Ok(result);
        }
        catch (ExternalApiException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message });
        }
    }

    [HttpGet("current")]
    public IActionResult Current()
    {
        return Ok(new CurrentWorkstationResponse(
            _workstationCodeProvider.GetWorkstationCode(),
            _workstationCodeProvider.GetMachineName(),
            _sessionState.WorkstationCode,
            _sessionState.IsWorkstationBound));
    }
}
