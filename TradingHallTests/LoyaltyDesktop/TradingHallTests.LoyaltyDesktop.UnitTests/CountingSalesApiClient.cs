using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

internal sealed class CountingSalesApiClient : ISalesApiClient
{
    public int CalculateCalls { get; private set; }

    public Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, string machineName, string token, CancellationToken cancellationToken)
        => Task.FromResult(new EnsureWorkstationModel(workstationCode, "queue", true));

    public Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, string token, CancellationToken cancellationToken)
    {
        CalculateCalls++;
        return Task.FromResult(new PurchaseLoyaltyResultModel(1, "Calculated", request.InitialAmount, 0m, 0m, 0m, null, null, Array.Empty<int>()));
    }

    public Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, string token, CancellationToken cancellationToken)
        => Task.FromResult(new WorkflowOperationModel(receiptId, "Confirmed", "OK"));

    public Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, string token, CancellationToken cancellationToken)
        => Task.FromResult(new WorkflowOperationModel(receiptId, "RolledBack", reason));

    public Task<ReceiptStatusModel> GetReceiptAsync(int receiptId, string token, CancellationToken cancellationToken)
        => Task.FromResult(new ReceiptStatusModel(receiptId, "Calculated", "POS", 1m, 1m, 0m, null, null, null));
}
