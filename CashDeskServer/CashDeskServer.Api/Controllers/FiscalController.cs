using System.Text;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Fiscal;
using CashDeskServer.Api.Services.Audit;
using CashDeskServer.Api.Services.Fiscal;
using Microsoft.AspNetCore.Mvc;

namespace CashDeskServer.Api.Controllers;

[ApiController]
[Route("api/fiscal")]
public sealed class FiscalController : ControllerBase
{
    private readonly ILocalCashDeskStorage _storage;
    private readonly IFiscalPrinterService _fiscalPrinterService;
    private readonly ICashOperationLogger _operationLogger;

    public FiscalController(
        ILocalCashDeskStorage storage,
        IFiscalPrinterService fiscalPrinterService,
        ICashOperationLogger? operationLogger = null)
    {
        _storage = storage;
        _fiscalPrinterService = fiscalPrinterService;
        _operationLogger = operationLogger ?? NoopCashOperationLogger.Instance;
    }

    [HttpPost("receipts/{localReceiptId}/fiscalize")]
    public async Task<IActionResult> Fiscalize([FromRoute] string localReceiptId, CancellationToken cancellationToken)
    {
        var receipt = await _storage.GetReceiptAsync(localReceiptId, null, cancellationToken);
        if (receipt is null)
        {
            return NotFound(new { error = "Чек не найден" });
        }

        if (receipt.Status != "Confirmed" && receipt.Status != "Fiscalized")
        {
            return BadRequest(new { error = "Фискализировать можно только подтверждённый чек" });
        }

        if (receipt.FiscalStatus == "Fiscalized")
        {
            return Ok(ToFiscalizeResponse(receipt, "Чек уже фискализирован"));
        }

        var result = await _fiscalPrinterService.FiscalizeAsync(receipt, cancellationToken);
        var updatedReceipt = await _storage.UpdateFiscalInfoAsync(localReceiptId, result, cancellationToken);

        if (!result.IsSuccess)
        {
            return BadRequest(new
            {
                error = result.ErrorMessage ?? "Не получилось фискализировать чек",
                receipt = updatedReceipt
            });
        }

        await _operationLogger.LogAsync(
            "Fiscalized",
            "Чек фискализирован",
            updatedReceipt.ShiftId,
            updatedReceipt.LocalReceiptId,
            new
            {
                updatedReceipt.FiscalNumber,
                updatedReceipt.FiscalDocumentNumber,
                updatedReceipt.FiscalSign
            },
            cancellationToken);

        return Ok(ToFiscalizeResponse(updatedReceipt, "Чек фискализирован"));
    }

    [HttpGet("receipts/{localReceiptId}/print")]
    public async Task<IActionResult> Print([FromRoute] string localReceiptId, CancellationToken cancellationToken)
    {
        var receipt = await _storage.GetReceiptAsync(localReceiptId, null, cancellationToken);
        if (receipt is null)
        {
            return NotFound(new { error = "Чек не найден" });
        }

        if (receipt.Status != "Confirmed" && receipt.Status != "Fiscalized")
        {
            return BadRequest(new { error = "Печатать можно только подтверждённый чек" });
        }

        var response = new PrintReceiptResponse(BuildReceiptText(receipt));
        await _operationLogger.LogAsync(
            "ReceiptPrinted",
            "Кассовый чек напечатан",
            receipt.ShiftId,
            receipt.LocalReceiptId,
            new { receipt.ErpReceiptId },
            cancellationToken);

        return Ok(response);
    }

    private static FiscalizeReceiptResponse ToFiscalizeResponse(LocalReceipt receipt, string message)
    {
        return new FiscalizeReceiptResponse(
            receipt,
            message,
            receipt.FiscalNumber,
            receipt.FiscalDocumentNumber,
            receipt.FiscalSign,
            receipt.FiscalizedAt);
    }

    private static string BuildReceiptText(LocalReceipt receipt)
    {
        var builder = new StringBuilder();

        builder.AppendLine("КАССОВЫЙ ЧЕК");
        builder.AppendLine($"Локальный чек: {receipt.LocalReceiptId}");
        builder.AppendLine($"Чек ERP: {receipt.ErpReceiptId}");
        builder.AppendLine($"Кассир: {receipt.CashierName ?? receipt.CashierLogin ?? "Не указан"}");
        builder.AppendLine($"Рабочее место: {receipt.WorkstationCode}");
        builder.AppendLine($"Дата: {receipt.CreatedAt:yyyy-MM-dd HH:mm:ss} UTC");
        builder.AppendLine();
        builder.AppendLine("Товары:");

        foreach (var item in receipt.Items)
        {
            var lineAmount = item.Quantity * item.Price;
            var productName = string.IsNullOrWhiteSpace(item.ProductName) ? string.Empty : $"; name: {item.ProductName}";
            var barcode = string.IsNullOrWhiteSpace(item.Barcode) ? string.Empty : $"; barcode: {item.Barcode}";
            builder.AppendLine(
                $"productId: {item.ProductId}{productName}{barcode}; quantity: {item.Quantity:0.###}; price: {item.Price:0.00}; сумма: {lineAmount:0.00}");
        }

        builder.AppendLine();
        builder.AppendLine($"Сумма до скидок: {receipt.InitialAmount:0.00}");
        builder.AppendLine($"Итоговая сумма: {receipt.FinalAmount:0.00}");
        builder.AppendLine($"Способ оплаты: {receipt.PaymentType ?? "Не указан"}");
        builder.AppendLine($"Оплачено: {receipt.PaidAmount:0.00}");
        builder.AppendLine($"Статус чека: {receipt.Status}");

        if (receipt.FiscalStatus != "Fiscalized")
        {
            builder.AppendLine("Чек ещё не фискализирован");
        }
        else
        {
            builder.AppendLine($"Фискальный номер: {receipt.FiscalNumber}");
            builder.AppendLine($"Фискальный документ: {receipt.FiscalDocumentNumber}");
            builder.AppendLine($"Фискальный признак: {receipt.FiscalSign}");
        }

        builder.AppendLine("Спасибо за покупку!");

        return builder.ToString();
    }
}
