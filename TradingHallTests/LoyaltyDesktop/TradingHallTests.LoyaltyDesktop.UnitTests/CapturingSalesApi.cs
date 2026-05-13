using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

internal sealed class CapturingSalesApi : ISalesApiClient
{
    public string? LastEnsuredWorkstation { get; private set; }
    public string? LastConfirmedWorkstation { get; private set; }
    public string? LastRollbackReason { get; private set; }
    public string? LastRollbackWorkstation { get; private set; }

    public Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, string machineName, string token, CancellationToken cancellationToken)
    {
        LastEnsuredWorkstation = workstationCode;
        return Task.FromResult(new EnsureWorkstationModel(workstationCode, $"queue.{workstationCode}", true));
    }

    public Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, string token, CancellationToken cancellationToken)
        => Task.FromResult(new PurchaseLoyaltyResultModel(1, "Calculated", request.InitialAmount, 0m, 0m, 0m, null, null, Array.Empty<int>()));

    public Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, string token, CancellationToken cancellationToken)
    {
        LastConfirmedWorkstation = workstationCode;
        return Task.FromResult(new WorkflowOperationModel(receiptId, "Confirmed", "ok"));
    }

    public Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, string token, CancellationToken cancellationToken)
    {
        LastRollbackReason = reason;
        LastRollbackWorkstation = workstationCode;
        return Task.FromResult(new WorkflowOperationModel(receiptId, "RolledBack", reason));
    }

    public Task<ReceiptStatusModel> GetReceiptAsync(int receiptId, string token, CancellationToken cancellationToken)
        => Task.FromResult(new ReceiptStatusModel(receiptId, "New", "POS", 0m, 0m, 0m, null, null, null));
}
