using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Services.Audit;
using CashDeskServer.Api.Services.Invoices;
using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Mvc;

namespace CashDeskServer.Api.Controllers;

[ApiController]
[Route("api/invoices")]
public sealed class InvoiceController : ControllerBase
{
    private readonly IInvoiceService _invoiceService;
    private readonly ILocalCashDeskStorage _storage;
    private readonly CashDeskSessionState _sessionState;
    private readonly WorkstationCodeProvider _workstationCodeProvider;
    private readonly ICashOperationLogger _operationLogger;

    public InvoiceController(
        IInvoiceService invoiceService,
        ILocalCashDeskStorage storage,
        CashDeskSessionState sessionState,
        WorkstationCodeProvider workstationCodeProvider,
        ICashOperationLogger? operationLogger = null)
    {
        _invoiceService = invoiceService;
        _storage = storage;
        _sessionState = sessionState;
        _workstationCodeProvider = workstationCodeProvider;
        _operationLogger = operationLogger ?? NoopCashOperationLogger.Instance;
    }

    [HttpPost("from-receipt/{localReceiptId}")]
    public async Task<IActionResult> CreateFromReceipt(
        [FromRoute] string localReceiptId,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await _invoiceService.CreateInvoiceAsync(localReceiptId, cancellationToken);
            if (response.Message == "Накладная создана")
            {
                await _operationLogger.LogAsync(
                    "InvoiceCreated",
                    "Товарная накладная создана",
                    response.Invoice.ShiftId,
                    response.Invoice.LocalReceiptId,
                    new { response.Invoice.InvoiceNumber },
                    cancellationToken);
            }

            return Ok(response);
        }
        catch (InvalidOperationException ex) when (ex.Message == "Чек не найден")
        {
            return NotFound(new { error = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("{invoiceNumber}")]
    public async Task<IActionResult> Get(
        [FromRoute] string invoiceNumber,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _invoiceService.GetInvoiceAsync(invoiceNumber, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    [HttpGet("{invoiceNumber}/print")]
    public async Task<IActionResult> Print(
        [FromRoute] string invoiceNumber,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await _invoiceService.PrintInvoiceAsync(invoiceNumber, cancellationToken);
            var invoice = await _invoiceService.GetInvoiceAsync(invoiceNumber, cancellationToken);
            await _operationLogger.LogAsync(
                "InvoicePrinted",
                "Товарная накладная напечатана",
                invoice.ShiftId,
                invoice.LocalReceiptId,
                new { invoice.InvoiceNumber },
                cancellationToken);

            return Ok(response);
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    [HttpGet("by-receipt/{localReceiptId}")]
    public async Task<IActionResult> GetByReceipt(
        [FromRoute] string localReceiptId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _invoiceService.GetReceiptInvoiceAsync(localReceiptId, cancellationToken));
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(new { error = ex.Message });
        }
    }

    [HttpGet("current-shift")]
    public async Task<IActionResult> GetCurrentShiftInvoices(CancellationToken cancellationToken)
    {
        var workstationCode = GetWorkstationCode();
        var shift = await _storage.GetCurrentShiftAsync(workstationCode, cancellationToken)
            ?? await _storage.GetLastShiftAsync(workstationCode, cancellationToken);

        if (shift is null)
        {
            return NotFound(new { error = "Смены ещё не создавались" });
        }

        return Ok(await _invoiceService.GetInvoicesByShiftAsync(shift.ShiftId, cancellationToken));
    }

    private string GetWorkstationCode()
    {
        return _sessionState.WorkstationCode ?? _workstationCodeProvider.GetWorkstationCode();
    }
}
