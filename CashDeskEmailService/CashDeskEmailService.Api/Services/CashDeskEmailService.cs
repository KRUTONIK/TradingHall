using CashDeskEmailService.Api.Models;
using CashDeskEmailService.Api.Storage;

namespace CashDeskEmailService.Api.Services;

public sealed class CashDeskEmailService : ICashDeskEmailService
{
    private readonly IEmailSender _emailSender;
    private readonly IEmailReceiptStorage _storage;
    private readonly IReceiptPdfBuilder _receiptPdfBuilder;
    private readonly IInvoicePdfBuilder _invoicePdfBuilder;

    public CashDeskEmailService(
        IEmailSender emailSender,
        IEmailReceiptStorage storage,
        IReceiptPdfBuilder receiptPdfBuilder,
        IInvoicePdfBuilder invoicePdfBuilder)
    {
        _emailSender = emailSender;
        _storage = storage;
        _receiptPdfBuilder = receiptPdfBuilder;
        _invoicePdfBuilder = invoicePdfBuilder;
    }

    public async Task<SendReceiptEmailResponse> SendReceiptAsync(
        SendReceiptEmailRequest request,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var message = DocumentEmailBuilder.CreateMessage(request, now);
        await _storage.SaveAsync(message, cancellationToken);

        try
        {
            var pdfBytes = await BuildPdfAsync(message, cancellationToken);
            if (pdfBytes.Length == 0)
            {
                message.Status = "Failed";
                message.ErrorMessage = "PDF-документ не сформирован";
                await _storage.SaveAsync(message, cancellationToken);
                return ToResponse(message);
            }

            var email = DocumentEmailBuilder.BuildEmailMessage(
                message,
                new EmailAttachment(
                    message.AttachmentName,
                    "application/pdf",
                    pdfBytes));

            var emailResult = await _emailSender.SendAsync(email, cancellationToken);
            if (emailResult.Success)
            {
                message.Status = "Sent";
                message.SentAt = DateTime.UtcNow;
                message.ErrorMessage = null;
            }
            else
            {
                message.Status = "Failed";
                message.ErrorMessage = emailResult.ErrorMessage ?? "Не удалось отправить документ";
            }
        }
        catch (Exception ex)
        {
            message.Status = "Failed";
            message.ErrorMessage = ex.Message;
        }

        await _storage.SaveAsync(message, cancellationToken);
        return ToResponse(message);
    }

    public Task<EmailReceiptMessage?> GetMessageAsync(string messageId, CancellationToken cancellationToken)
    {
        return _storage.GetAsync(messageId, cancellationToken);
    }

    public Task<IReadOnlyCollection<EmailReceiptMessage>> GetMessagesAsync(CancellationToken cancellationToken)
    {
        return _storage.GetAllAsync(cancellationToken);
    }

    private async Task<byte[]> BuildPdfAsync(EmailReceiptMessage message, CancellationToken cancellationToken)
    {
        return message.DocumentType switch
        {
            EmailDocumentTypes.Receipt when message.Receipt is not null
                => await _receiptPdfBuilder.BuildReceiptPdfAsync(message.Receipt, cancellationToken),
            EmailDocumentTypes.Invoice when message.Invoice is not null
                => await _invoicePdfBuilder.BuildInvoicePdfAsync(message.Invoice, cancellationToken),
            _ => throw new InvalidOperationException("PDF-документ не сформирован")
        };
    }

    private static SendReceiptEmailResponse ToResponse(EmailReceiptMessage message)
    {
        return new SendReceiptEmailResponse(
            message.MessageId,
            message.Status,
            message.CustomerEmail,
            message.CreatedAt,
            message.SentAt,
            message.ErrorMessage,
            message.AttachmentName,
            message.DocumentType);
    }
}
