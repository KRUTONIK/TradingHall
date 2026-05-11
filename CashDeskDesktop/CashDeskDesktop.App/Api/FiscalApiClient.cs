using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Api;

public sealed class FiscalApiClient
{
    private readonly CashDeskApiClient _api;

    internal FiscalApiClient(CashDeskApiClient api)
    {
        _api = api;
    }

    public Task<FiscalizeResponse> FiscalizeAsync(string localReceiptId, CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<FiscalizeResponse>($"/api/fiscal/receipts/{localReceiptId}/fiscalize", cancellationToken: cancellationToken);
    }

    public Task<PrintReceiptResponse> PrintAsync(string localReceiptId, CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<PrintReceiptResponse>($"/api/fiscal/receipts/{localReceiptId}/print", cancellationToken);
    }
}
