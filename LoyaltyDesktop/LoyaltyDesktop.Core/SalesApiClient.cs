using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed class SalesApiClient : ISalesApiClient
{
    private readonly HttpClient _client;
    public SalesApiClient(HttpClient client) => _client = client;

    public async Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, string machineName, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/desktop/workstations/ensure", new { workstationCode, machineName, clientType = "loyalty-module" }, cancellationToken)).ReadOrThrowAsync<EnsureWorkstationModel>();
    }

    public async Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/desktop/sales/calculate", new
        {
            deviceCode = request.DeviceCode,
            customerPhone = request.CustomerPhone,
            initialAmount = request.InitialAmount,
            couponCode = request.CouponCode,
            requestedBonuses = request.RequestedBonuses,
            workstationCode = request.WorkstationCode,
            items = request.Items.Select(x => new { productId = x.ProductId, quantity = x.Quantity, price = x.Price, categoryId = x.CategoryId }).ToArray()
        }, cancellationToken)).ReadOrThrowAsync<PurchaseLoyaltyResultModel>();
    }

    public async Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/desktop/sales/confirm", new { receiptId, workstationCode }, cancellationToken)).ReadOrThrowAsync<WorkflowOperationModel>();
    }

    public async Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/desktop/sales/rollback", new { receiptId, workstationCode, reason }, cancellationToken)).ReadOrThrowAsync<WorkflowOperationModel>();
    }

    public async Task<ReceiptStatusModel> GetReceiptAsync(int receiptId, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync($"api/desktop/sales/receipts/{receiptId}", cancellationToken)).ReadOrThrowAsync<ReceiptStatusModel>();
    }
}
