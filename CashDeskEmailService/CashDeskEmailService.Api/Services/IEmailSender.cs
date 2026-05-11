using CashDeskEmailService.Api.Models;

namespace CashDeskEmailService.Api.Services;

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
