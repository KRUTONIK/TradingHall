using CashDeskServer.Api.Models.EmailReceipts;

namespace CashDeskServer.Api.Clients;

public interface IEmailReceiptClient
{
    Task<SendReceiptEmailResponse> SendReceiptAsync(
        SendReceiptEmailRequest request,
        CancellationToken cancellationToken);
}
