using CashDeskEmailService.Api.Models;

namespace CashDeskEmailService.Api.Services;

public interface ICashDeskEmailService
{
    Task<SendReceiptEmailResponse> SendReceiptAsync(
        SendReceiptEmailRequest request,
        CancellationToken cancellationToken);

    Task<EmailReceiptMessage?> GetMessageAsync(string messageId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<EmailReceiptMessage>> GetMessagesAsync(CancellationToken cancellationToken);
}
