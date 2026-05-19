using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Api;

public sealed class ReceiptApiClient
{
    private readonly CashDeskApiClient _api;

    internal ReceiptApiClient(CashDeskApiClient api)
    {
        _api = api;
    }

    public Task<CreateDraftReceiptResponse> CreateDraftAsync(CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<CreateDraftReceiptResponse>(
            "/api/cash/receipts",
            cancellationToken: cancellationToken);
    }

    public Task<LocalReceiptDto> AddItemAsync(string localReceiptId, int productId, decimal quantity, CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<LocalReceiptDto>(
            $"/api/cash/receipts/{localReceiptId}/items",
            new AddReceiptItemRequest { ProductId = productId, Quantity = quantity },
            cancellationToken);
    }

    public Task<LocalReceiptDto> AddItemByBarcodeAsync(string localReceiptId, string barcode, decimal quantity, CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<LocalReceiptDto>(
            $"/api/cash/receipts/{localReceiptId}/items/by-barcode",
            new AddItemByBarcodeRequest { Barcode = barcode, Quantity = quantity },
            cancellationToken);
    }

    public Task<ErpProductDto> GetProductByBarcodeAsync(string barcode, CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<ErpProductDto>(
            $"/api/cash/products/by-barcode/{Uri.EscapeDataString(barcode)}",
            cancellationToken);
    }

    public Task<CashDeskStatusDto> GetCashDeskStatusAsync(CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<CashDeskStatusDto>("/api/cash/status", cancellationToken);
    }

    public Task<LocalReceiptDto> DeleteItemAsync(string localReceiptId, int productId, CancellationToken cancellationToken = default)
    {
        return _api.DeleteAsync<LocalReceiptDto>($"/api/cash/receipts/{localReceiptId}/items/{productId}", cancellationToken);
    }

    public Task<CalculateReceiptResponse> CalculateAsync(
        string localReceiptId,
        CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<CalculateReceiptResponse>(
            $"/api/cash/receipts/{localReceiptId}/calculate",
            cancellationToken: cancellationToken);
    }

    public Task<SendReceiptToErpResponse> SendToErpAsync(
        string localReceiptId,
        CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<SendReceiptToErpResponse>(
            $"/api/cash/receipts/{localReceiptId}/send-to-erp",
            cancellationToken: cancellationToken);
    }

    public Task<ConfirmReceiptResponse> ConfirmPaidAsync(string localReceiptId, CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<ConfirmReceiptResponse>(
            "/api/cash/confirm-paid",
            new ConfirmPaidRequest { LocalReceiptId = localReceiptId },
            cancellationToken);
    }

    public Task<LocalReceiptDto> GetAsync(string localReceiptId, CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<LocalReceiptDto>($"/api/cash/receipts/{localReceiptId}", cancellationToken);
    }

    public Task<List<LocalReceiptPaymentDto>> GetPaymentsAsync(
        string localReceiptId,
        CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<List<LocalReceiptPaymentDto>>(
            $"/api/cash/receipts/{localReceiptId}/payments",
            cancellationToken);
    }

    public Task<List<ReceiptHistoryItemDto>> GetCurrentShiftReceiptsAsync(CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<List<ReceiptHistoryItemDto>>("/api/cash/receipts/current-shift", cancellationToken);
    }

    public Task<ConfirmReceiptResponse> RollbackAsync(string localReceiptId, int? erpReceiptId, string reason, CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<ConfirmReceiptResponse>(
            "/api/cash/rollback",
            new RollbackWorkflowRequest { LocalReceiptId = localReceiptId, ReceiptId = erpReceiptId, Reason = reason },
            cancellationToken);
    }

    public Task<CancelReceiptResponse> CancelAsync(string localReceiptId, CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<CancelReceiptResponse>(
            $"/api/cash/receipts/{localReceiptId}/cancel",
            cancellationToken: cancellationToken);
    }

    public Task<CancelReceiptResponse> CancelPaymentAsync(string localReceiptId, CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<CancelReceiptResponse>(
            $"/api/cash/receipts/{localReceiptId}/cancel-payment",
            cancellationToken: cancellationToken);
    }

    public Task<SendEmailReceiptResponse> SendEmailAsync(
        string localReceiptId,
        string customerEmail,
        CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<SendEmailReceiptResponse>(
            $"/api/receipts/{localReceiptId}/send-email",
            new SendEmailReceiptRequest
            {
                CustomerEmail = customerEmail
            },
            cancellationToken);
    }

    public Task<SendEmailReceiptResponse> SendInvoiceEmailAsync(
        string localReceiptId,
        string customerEmail,
        CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<SendEmailReceiptResponse>(
            $"/api/receipts/{localReceiptId}/send-invoice-email",
            new SendEmailReceiptRequest
            {
                CustomerEmail = customerEmail
            },
            cancellationToken);
    }
}
