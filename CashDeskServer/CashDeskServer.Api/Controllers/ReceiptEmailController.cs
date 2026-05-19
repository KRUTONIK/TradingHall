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
        "Paid",
        "CompletedOffline",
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
    public Task<IActionResult> SendReceiptEmail(
        [FromRoute] string localReceiptId,
        [FromBody] SendEmailReceiptRequest request,
        CancellationToken cancellationToken)
    {
        return SendDocumentAsync(localReceiptId, request, EmailDocumentTypes.Receipt, cancellationToken);
    }

    [HttpPost("{localReceiptId}/send-invoice-email")]
    public Task<IActionResult> SendInvoiceEmail(
        [FromRoute] string localReceiptId,
        [FromBody] SendEmailReceiptRequest request,
        CancellationToken cancellationToken)
    {
        return SendDocumentAsync(localReceiptId, request, EmailDocumentTypes.Invoice, cancellationToken);
    }

    private async Task<IActionResult> SendDocumentAsync(
        string localReceiptId,
        SendEmailReceiptRequest request,
        string documentType,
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
            return BadRequest(new { error = "Чек ещё не оплачен" });
        }

        var emailRequest = string.Equals(documentType, EmailDocumentTypes.Invoice, StringComparison.Ordinal)
            ? await BuildInvoiceEmailRequestAsync(receipt, request.CustomerEmail.Trim(), cancellationToken)
            : BuildReceiptEmailRequest(receipt, request.CustomerEmail.Trim());

        try
        {
            var emailResult = await _emailReceiptClient.SendReceiptAsync(emailRequest, cancellationToken);
            await SaveEmailLogAsync(receipt.LocalReceiptId, emailResult, cancellationToken);

            await _operationLogger.LogAsync(
                "ReceiptPrinted",
                string.Equals(documentType, EmailDocumentTypes.Invoice, StringComparison.Ordinal)
                    ? "Товарная накладная PDF отправлена на email"
                    : "PDF-чек отправлен на email",
                receipt.ShiftId,
                receipt.LocalReceiptId,
                new
                {
                    emailResult.CustomerEmail,
                    emailResult.Status,
                    emailResult.MessageId,
                    emailResult.AttachmentName,
                    emailResult.DocumentType
                },
                cancellationToken);

            var isSent = string.Equals(emailResult.Status, "Sent", StringComparison.OrdinalIgnoreCase);
            return Ok(new SendEmailReceiptResponse
            {
                Status = emailResult.Status,
                Message = isSent ? "Документ отправлен на email" : "Не удалось отправить документ",
                AttachmentName = emailResult.AttachmentName,
                EmailResult = emailResult
            });
        }
        catch (ExternalApiException ex)
        {
            var failedResult = CreateFailedResult(emailRequest, ex.Message);
            await SaveEmailLogAsync(receipt.LocalReceiptId, failedResult, cancellationToken);

            return StatusCode(StatusCodes.Status202Accepted, new SendEmailReceiptResponse
            {
                Status = failedResult.Status,
                Message = "Не удалось отправить документ",
                AttachmentName = failedResult.AttachmentName,
                EmailResult = failedResult
            });
        }
    }

    private static SendReceiptEmailRequest BuildReceiptEmailRequest(LocalReceipt receipt, string customerEmail)
    {
        return new SendReceiptEmailRequest
        {
            CustomerEmail = customerEmail,
            DocumentType = EmailDocumentTypes.Receipt,
            Receipt = new ReceiptEmailModel
            {
                LocalReceiptId = receipt.LocalReceiptId,
                ErpReceiptId = receipt.ErpReceiptId > 0 ? receipt.ErpReceiptId : null,
                CreatedAt = receipt.CreatedAt,
                CashierName = receipt.CashierName ?? receipt.CashierLogin,
                WorkstationCode = receipt.WorkstationCode,
                InitialAmount = receipt.InitialAmount,
                DiscountAmount = Math.Max(0m, receipt.InitialAmount - receipt.FinalAmount),
                TotalAmount = receipt.FinalAmount,
                PaidAmount = receipt.PaidAmount,
                Items = receipt.Items.Select(item => new ReceiptEmailItem(
                    item.ProductName,
                    item.Barcode,
                    item.ProductId,
                    item.Quantity,
                    item.Price,
                    item.LineTotal)).ToList(),
                Payments = receipt.Payments.Select(payment => new ReceiptEmailPayment(
                    payment.PaymentType,
                    payment.Amount,
                    payment.ReceivedAmount,
                    payment.ChangeAmount,
                    payment.CertificateCode,
                    payment.ExternalProvider,
                    payment.ExternalPaymentId)).ToList()
            }
        };
    }

    private async Task<SendReceiptEmailRequest> BuildInvoiceEmailRequestAsync(
        LocalReceipt receipt,
        string customerEmail,
        CancellationToken cancellationToken)
    {
        var invoiceResponse = await _invoiceService.CreateInvoiceAsync(receipt.LocalReceiptId, cancellationToken);
        return new SendReceiptEmailRequest
        {
            CustomerEmail = customerEmail,
            DocumentType = EmailDocumentTypes.Invoice,
            Invoice = new InvoiceEmailModel
            {
                LocalReceiptId = invoiceResponse.Invoice.LocalReceiptId,
                InvoiceNumber = invoiceResponse.Invoice.InvoiceNumber,
                ErpReceiptId = invoiceResponse.Invoice.ErpReceiptId > 0 ? invoiceResponse.Invoice.ErpReceiptId : null,
                CreatedAt = invoiceResponse.Invoice.CreatedAt,
                CashierName = invoiceResponse.Invoice.CashierName,
                WorkstationCode = invoiceResponse.Invoice.WorkstationCode,
                TotalAmount = invoiceResponse.Invoice.TotalAmount,
                Items = receipt.Items.Select(item => new InvoiceEmailItem(
                    item.ProductName,
                    item.Barcode,
                    item.ProductId,
                    item.Quantity,
                    item.Price,
                    item.LineTotal)).ToList()
            }
        };
    }

    private static SendReceiptEmailResponse CreateFailedResult(
        SendReceiptEmailRequest request,
        string errorMessage)
    {
        var attachmentName = string.Equals(request.DocumentType, EmailDocumentTypes.Invoice, StringComparison.OrdinalIgnoreCase)
            ? $"invoice_{request.Invoice?.LocalReceiptId ?? "unknown"}.pdf"
            : $"receipt_{request.Receipt?.LocalReceiptId ?? "unknown"}.pdf";

        return new SendReceiptEmailResponse
        {
            MessageId = string.Empty,
            Status = "Failed",
            CustomerEmail = request.CustomerEmail,
            CreatedAt = DateTime.UtcNow,
            SentAt = null,
            ErrorMessage = errorMessage,
            AttachmentName = attachmentName,
            DocumentType = string.Equals(request.DocumentType, EmailDocumentTypes.Invoice, StringComparison.OrdinalIgnoreCase)
                ? EmailDocumentTypes.Invoice
                : EmailDocumentTypes.Receipt
        };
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
                emailResult.DocumentType,
                string.IsNullOrWhiteSpace(emailResult.AttachmentName) ? null : emailResult.AttachmentName,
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
            return "Введите email покупателя";
        }

        if (!EmailRegex.IsMatch(request.CustomerEmail.Trim()))
        {
            return "Некорректный email";
        }

        return null;
    }
}
