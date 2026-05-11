using System.Text;
using System.Text.RegularExpressions;
using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.EmailReceipts;
using CashDeskServer.Api.Services.Audit;
using CashDeskServer.Api.Services.Invoices;
using Microsoft.AspNetCore.Mvc;

namespace CashDeskServer.Api.Controllers;

[ApiController]
[Route("api/receipts")]
public sealed class ReceiptEmailController : ControllerBase
{
    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly HashSet<string> CompletedStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Confirmed",
        "Fiscalized",
        "Synced"
    };

    private readonly ILocalCashDeskStorage _storage;
    private readonly IInvoiceService _invoiceService;
    private readonly IEmailReceiptClient _emailReceiptClient;
    private readonly ICashOperationLogger _operationLogger;

    public ReceiptEmailController(
        ILocalCashDeskStorage storage,
        IInvoiceService invoiceService,
        IEmailReceiptClient emailReceiptClient,
        ICashOperationLogger? operationLogger = null)
    {
        _storage = storage;
        _invoiceService = invoiceService;
        _emailReceiptClient = emailReceiptClient;
        _operationLogger = operationLogger ?? NoopCashOperationLogger.Instance;
    }

    [HttpPost("{localReceiptId}/send-email")]
    public async Task<IActionResult> SendEmail(
        [FromRoute] string localReceiptId,
        [FromBody] SendEmailReceiptRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateRequest(request);
        if (validationError is not null)
        {
            return BadRequest(new { error = validationError });
        }

        var receipt = await _storage.GetReceiptAsync(localReceiptId, null, cancellationToken);
        if (receipt is null)
        {
            return NotFound(new { error = "Чек не найден" });
        }

        if (!CompletedStatuses.Contains(receipt.Status))
        {
            return BadRequest(new { error = "Электронный чек можно отправить только по завершённому чеку" });
        }

        var invoiceText = request.IncludeInvoice
            ? await GetInvoiceTextAsync(localReceiptId, cancellationToken)
            : null;

        var emailRequest = new SendReceiptEmailRequest
        {
            LocalReceiptId = receipt.LocalReceiptId,
            ErpReceiptId = receipt.ErpReceiptId,
            CustomerEmail = request.CustomerEmail.Trim(),
            Subject = $"Электронный чек {receipt.ErpReceiptId}",
            ReceiptText = BuildReceiptText(receipt),
            InvoiceText = invoiceText,
            CashierName = receipt.CashierName ?? receipt.CashierLogin,
            WorkstationCode = receipt.WorkstationCode,
            TotalAmount = receipt.FinalAmount,
            CreatedAt = receipt.CreatedAt
        };

        try
        {
            var emailResult = await _emailReceiptClient.SendReceiptAsync(emailRequest, cancellationToken);
            await SaveEmailLogAsync(receipt.LocalReceiptId, emailResult, cancellationToken);

            await _operationLogger.LogAsync(
                "ReceiptPrinted",
                "Электронный чек отправлен на email",
                receipt.ShiftId,
                receipt.LocalReceiptId,
                new { emailResult.CustomerEmail, emailResult.Status, emailResult.MessageId },
                cancellationToken);

            var message = emailResult.Status == "Sent"
                ? "Электронный чек отправлен"
                : "Не получилось отправить электронный чек";

            return Ok(new SendEmailReceiptResponse(message, emailResult));
        }
        catch (ExternalApiException ex)
        {
            var failedResult = new SendReceiptEmailResponse
            {
                MessageId = string.Empty,
                Status = "Failed",
                CustomerEmail = request.CustomerEmail.Trim(),
                CreatedAt = DateTime.UtcNow,
                SentAt = null,
                ErrorMessage = ex.Message
            };

            await SaveEmailLogAsync(receipt.LocalReceiptId, failedResult, cancellationToken);
            return StatusCode(StatusCodes.Status202Accepted, new
            {
                message = "Сервис email сейчас недоступен, отправку можно повторить позже",
                emailResult = failedResult
            });
        }
    }

    private async Task<string?> GetInvoiceTextAsync(string localReceiptId, CancellationToken cancellationToken)
    {
        var invoice = await _invoiceService.CreateInvoiceAsync(localReceiptId, cancellationToken);
        var print = await _invoiceService.PrintInvoiceAsync(invoice.Invoice.InvoiceNumber, cancellationToken);
        return print.InvoiceText;
    }

    private async Task SaveEmailLogAsync(
        string localReceiptId,
        SendReceiptEmailResponse emailResult,
        CancellationToken cancellationToken)
    {
        await _storage.AddEmailReceiptLogAsync(
            new LocalEmailReceiptLogDto(
                0,
                localReceiptId,
                emailResult.CustomerEmail,
                string.IsNullOrWhiteSpace(emailResult.MessageId) ? null : emailResult.MessageId,
                emailResult.Status,
                emailResult.ErrorMessage,
                emailResult.CreatedAt,
                emailResult.SentAt),
            cancellationToken);
    }

    private static string? ValidateRequest(SendEmailReceiptRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CustomerEmail))
        {
            return "Email покупателя не указан";
        }

        if (!EmailRegex.IsMatch(request.CustomerEmail.Trim()))
        {
            return "Email покупателя указан неверно";
        }

        return null;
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
            builder.AppendLine(
                $"{item.ProductId}; {item.ProductName ?? "Товар"}; количество: {item.Quantity:0.###}; цена: {item.Price:0.00}; сумма: {item.LineTotal:0.00}");
        }

        builder.AppendLine();
        builder.AppendLine($"Сумма до скидок: {receipt.InitialAmount:0.00}");
        builder.AppendLine($"Итого: {receipt.FinalAmount:0.00}");
        builder.AppendLine($"Оплачено: {receipt.PaidAmount:0.00}");
        builder.AppendLine($"Оплата: {receipt.PaymentType ?? "Не указана"}");
        builder.AppendLine($"Статус: {receipt.Status}");
        builder.AppendLine("Спасибо за покупку!");

        return builder.ToString();
    }
}
