using TradingHallERP.Application.Common.Exceptions;
using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TradingHallERP.Api.Controllers;

[ApiController]
[Authorize(Roles = "Cashier,Manager")]
[Route("api/sales")]
public sealed class SalesController : ControllerBase
{
    private readonly SalesWorkflowService _salesWorkflowService;
    private readonly IConfiguration _configuration;

    public SalesController(SalesWorkflowService salesWorkflowService, IConfiguration configuration)
    {
        _salesWorkflowService = salesWorkflowService;
        _configuration = configuration;
    }

    [HttpPost("calculate")]
    public async Task<ActionResult<CalculateReceiptResult>> Calculate(
        [FromBody] CalculateReceiptRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _salesWorkflowService.CalculateAsync(request, User, cancellationToken));
        }
        catch (AppException ex) when (TryGetReceiptId(ex, out var receiptId))
        {
            var workflow = await _salesWorkflowService.GetWorkflowStateAsync(receiptId, cancellationToken);
            var state = workflow?.State ?? GetDetailString(ex, "state") ?? "Failed";
            var details = workflow?.LastError
                ?? GetDetailString(ex, "lastError")
                ?? GetDetailString(ex, "details")
                ?? ex.Message;

            return StatusCode(ex.StatusCode, new
            {
                error = "Не удалось рассчитать чек",
                state,
                details
            });
        }
        catch (AppException ex)
        {
            return StatusCode(ex.StatusCode, new { code = ex.Code, message = ex.Message, details = ex.Details });
        }
    }

    [HttpPost("cashdesk/submit")]
    public async Task<ActionResult<CalculateReceiptResult>> SubmitCashDeskReceipt(
        [FromBody] SubmitCashDeskReceiptRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _salesWorkflowService.SubmitCashDeskReceiptAsync(request, User, cancellationToken));
        }
        catch (AppException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message, details = ex.Details });
        }
    }

    [AllowAnonymous]
    [HttpPost("cashdesk/offline-import")]
    public async Task<IActionResult> ImportOfflineCashDeskReceipt(
        [FromBody] ImportOfflineCashDeskReceiptRequest request,
        CancellationToken cancellationToken)
    {
        var sharedKey = Request.Headers["X-Internal-Key"].FirstOrDefault();
        if (!string.Equals(sharedKey, _configuration["InternalApi:SharedKey"], StringComparison.Ordinal))
        {
            return Unauthorized(new { code = "invalid_internal_key", message = "Некорректный внутренний ключ." });
        }

        try
        {
            var result = await _salesWorkflowService.ImportOfflineCashDeskReceiptAsync(request, cancellationToken);
            return Ok(new
            {
                success = true,
                erpReceiptId = result.ReceiptId,
                receiptId = result.ReceiptId,
                status = result.Status,
                message = result.Message
            });
        }
        catch (AppException ex)
        {
            return StatusCode(ex.StatusCode, new
            {
                success = false,
                code = ex.Code,
                message = ex.Message,
                details = ex.Details
            });
        }
        catch
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                success = false,
                code = "offline_import_failed",
                message = "Не удалось импортировать offline-чек"
            });
        }
    }

    [HttpPost("confirm")]
    public async Task<ActionResult<WorkflowResult>> Confirm(
        [FromBody] ConfirmReceiptRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _salesWorkflowService.ConfirmAsync(request, cancellationToken));
        }
        catch (AppException ex)
        {
            return StatusCode(ex.StatusCode, new { code = ex.Code, message = ex.Message, details = ex.Details });
        }
    }

    [HttpPost("rollback")]
    public async Task<ActionResult<WorkflowResult>> Rollback(
        [FromBody] RollbackReceiptRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _salesWorkflowService.RollbackAsync(request, cancellationToken));
        }
        catch (AppException ex)
        {
            return StatusCode(ex.StatusCode, new { code = ex.Code, message = ex.Message, details = ex.Details });
        }
    }

    [HttpGet("{receiptId:int}")]
    public async Task<IActionResult> GetReceipt(int receiptId, CancellationToken cancellationToken)
    {
        var receipt = await _salesWorkflowService.GetReceiptAsync(receiptId, cancellationToken);
        if (receipt is null)
        {
            return NotFound(new { code = "receipt_not_found", message = "Чек не найден." });
        }

        return Ok(receipt);
    }

    private static bool TryGetReceiptId(AppException exception, out int receiptId)
    {
        receiptId = 0;
        if (exception.Details is null || !exception.Details.TryGetValue("receiptId", out var value) || value is null)
        {
            return false;
        }

        if (value is int intValue)
        {
            receiptId = intValue;
            return true;
        }

        return int.TryParse(value.ToString(), out receiptId);
    }

    private static string? GetDetailString(AppException exception, string key)
    {
        if (exception.Details is null || !exception.Details.TryGetValue(key, out var value))
        {
            return null;
        }

        return value?.ToString();
    }
}
