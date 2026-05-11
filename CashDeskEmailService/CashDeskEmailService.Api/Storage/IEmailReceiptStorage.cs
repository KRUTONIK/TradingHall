using CashDeskEmailService.Api.Models;

namespace CashDeskEmailService.Api.Storage;

public interface IEmailReceiptStorage
{
    Task SaveAsync(EmailReceiptMessage message, CancellationToken cancellationToken);
    Task<EmailReceiptMessage?> GetAsync(string messageId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<EmailReceiptMessage>> GetAllAsync(CancellationToken cancellationToken);
}
