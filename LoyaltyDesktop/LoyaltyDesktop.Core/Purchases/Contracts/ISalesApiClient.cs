
namespace LoyaltyDesktop.Core.Purchases.Contracts;

public interface ISalesApiClient
{
    Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, string machineName, string token, CancellationToken cancellationToken);
    Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, string token, CancellationToken cancellationToken);
    Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, string token, CancellationToken cancellationToken);
    Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, string token, CancellationToken cancellationToken);
    Task<ReceiptStatusModel> GetReceiptAsync(int receiptId, string token, CancellationToken cancellationToken);
}
