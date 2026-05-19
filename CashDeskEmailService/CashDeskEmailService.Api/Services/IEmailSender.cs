using CashDeskEmailService.Api.Models;

namespace CashDeskEmailService.Api.Services;

public interface IEmailSender
{
    Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
