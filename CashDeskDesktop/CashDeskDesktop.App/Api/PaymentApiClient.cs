using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Api;

public sealed class PaymentApiClient
{
    private readonly CashDeskApiClient _api;

    internal PaymentApiClient(CashDeskApiClient api)
    {
        _api = api;
    }

    public Task<PayReceiptResponse> PayAsync(
        string localReceiptId,
        string paymentType,
        decimal amount,
        string? certificateCode = null,
        CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<PayReceiptResponse>(
            "/api/cash/pay",
            new PayReceiptRequest
            {
                LocalReceiptId = localReceiptId,
                PaymentType = paymentType,
                Amount = amount,
                CertificateCode = certificateCode
            },
            cancellationToken);
    }
}
