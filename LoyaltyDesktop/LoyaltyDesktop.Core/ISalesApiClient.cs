using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public interface ISalesApiClient
{
    Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, string machineName, string token, CancellationToken cancellationToken);
    Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, string token, CancellationToken cancellationToken);
    Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, string token, CancellationToken cancellationToken);
    Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, string token, CancellationToken cancellationToken);
    Task<ReceiptStatusModel> GetReceiptAsync(int receiptId, string token, CancellationToken cancellationToken);
}
