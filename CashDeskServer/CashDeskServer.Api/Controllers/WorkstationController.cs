using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Models.Workstation;
using CashDeskServer.Api.Services.Audit;
using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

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
    public async Task<IActionResult> Ensure(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] EnsureWorkstationRequest? request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_sessionState.CashierToken))
        {
            return Unauthorized(new { error = "Сначала войдите под кассиром" });
        }

        var workstationCode = !string.IsNullOrWhiteSpace(request?.WorkstationCode)
            ? request.WorkstationCode.Trim()
            : _workstationCodeProvider.GetWorkstationCode();
        var machineName = !string.IsNullOrWhiteSpace(request?.MachineName)
            ? request.MachineName.Trim()
            : _workstationCodeProvider.GetMachineName();

        if (string.IsNullOrWhiteSpace(workstationCode))
        {
            return BadRequest(new { error = "Код рабочего места обязателен" });
        }

        var payload = new EnsureWorkstationRequest(
            workstationCode,
            machineName,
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


    [NonAction]
    public Task<IActionResult> Ensure(CancellationToken cancellationToken)
        => Ensure(null, cancellationToken);

    [HttpGet("current")]
    public IActionResult Current()
    {
        var workstationCode = _workstationCodeProvider.GetWorkstationCode();
        if (string.IsNullOrWhiteSpace(workstationCode))
        {
            workstationCode = _sessionState.WorkstationCode ?? string.Empty;
        }

        return Ok(new CurrentWorkstationResponse(
            workstationCode,
            _workstationCodeProvider.GetMachineName(),
            _sessionState.WorkstationCode,
            !string.IsNullOrWhiteSpace(workstationCode)));
    }
}
