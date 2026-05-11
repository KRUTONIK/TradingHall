using System.Text;
using CashDeskEmailService.Api.Models;
using CashDeskEmailService.Api.Storage;

namespace CashDeskEmailService.Api.Services;

public sealed class CashDeskEmailService : ICashDeskEmailService
{
    private readonly IEmailSender _emailSender;
    private readonly IEmailReceiptStorage _storage;

    public CashDeskEmailService(IEmailSender emailSender, IEmailReceiptStorage storage)
    {
        _emailSender = emailSender;
        _storage = storage;
    }

    public async Task<SendReceiptEmailResponse> SendReceiptAsync(
        SendReceiptEmailRequest request,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var message = new EmailReceiptMessage
        {
            MessageId = Guid.NewGuid().ToString("N"),
            LocalReceiptId = request.LocalReceiptId,
            ErpReceiptId = request.ErpReceiptId,
            CustomerEmail = request.CustomerEmail.Trim(),
            Subject = string.IsNullOrWhiteSpace(request.Subject)
                ? "Электронный чек"
                : request.Subject.Trim(),
            ReceiptText = request.ReceiptText,
            InvoiceText = request.InvoiceText,
            CashierName = request.CashierName,
            WorkstationCode = request.WorkstationCode,
            TotalAmount = request.TotalAmount,
            Status = "Created",
            CreatedAt = now
        };

        await _storage.SaveAsync(message, cancellationToken);

        try
        {
            await _emailSender.SendAsync(
                new EmailMessage(
                    message.CustomerEmail,
                    message.Subject,
                    BuildEmailBody(message)),
                cancellationToken);

            message.Status = "Sent";
            message.SentAt = DateTime.UtcNow;
            message.ErrorMessage = null;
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

    private static string BuildEmailBody(EmailReceiptMessage message)
    {
        var builder = new StringBuilder();
        builder.AppendLine(message.ReceiptText);

        if (!string.IsNullOrWhiteSpace(message.InvoiceText))
        {
            builder.AppendLine();
            builder.AppendLine("------ Товарная накладная ------");
            builder.AppendLine(message.InvoiceText);
        }

        return builder.ToString();
    }

    private static SendReceiptEmailResponse ToResponse(EmailReceiptMessage message)
    {
        return new SendReceiptEmailResponse(
            message.MessageId,
            message.Status,
            message.CustomerEmail,
            message.CreatedAt,
            message.SentAt,
            message.ErrorMessage);
    }
}
