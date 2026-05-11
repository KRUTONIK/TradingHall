using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Api;

public sealed class InvoiceApiClient
{
    private readonly CashDeskApiClient _api;

    internal InvoiceApiClient(CashDeskApiClient api)
    {
        _api = api;
    }

    public Task<CreateInvoiceResponse> CreateFromReceiptAsync(string localReceiptId, CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<CreateInvoiceResponse>($"/api/invoices/from-receipt/{localReceiptId}", cancellationToken: cancellationToken);
    }

    public Task<InvoicePrintResponse> PrintAsync(string invoiceNumber, CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<InvoicePrintResponse>($"/api/invoices/{invoiceNumber}/print", cancellationToken);
    }
}
