using LoyaltyServer.Application.Models;

namespace LoyaltyServer.Application.Abstractions;

public interface ITradingHallErpClient
{
    Task<CashierMirrorDto> CashierLoginAsync(string login, string password, CancellationToken cancellationToken);
    Task<EnsureWorkstationResponse> AttachWorkstationAsync(string workstationCode, string machineName, CancellationToken cancellationToken);
    Task<bool> PingAsync(CancellationToken cancellationToken);

    Task<IReadOnlyCollection<ProductReferenceDto>> GetProductsAsync(string accessToken, CancellationToken cancellationToken)
        => throw new NotSupportedException("ERP gateway does not support product references.");

    Task<IReadOnlyCollection<CategoryReferenceDto>> GetCategoriesAsync(string accessToken, CancellationToken cancellationToken)
        => throw new NotSupportedException("ERP gateway does not support category references.");

    Task<EnsureWorkstationResponse> EnsureWorkstationAsync(EnsureWorkstationRequest request, string accessToken, CancellationToken cancellationToken)
        => throw new NotSupportedException("ERP gateway does not support workstation ensure.");

    Task<CalculateReceiptResult> CalculateReceiptAsync(DesktopCalculateReceiptRequest request, string accessToken, CancellationToken cancellationToken)
        => throw new NotSupportedException("ERP gateway does not support sales calculation.");

    Task<WorkflowResult> ConfirmReceiptAsync(DesktopConfirmReceiptRequest request, string accessToken, CancellationToken cancellationToken)
        => throw new NotSupportedException("ERP gateway does not support sales confirmation.");

    Task<WorkflowResult> RollbackReceiptAsync(DesktopRollbackReceiptRequest request, string accessToken, CancellationToken cancellationToken)
        => throw new NotSupportedException("ERP gateway does not support sales rollback.");

    Task<ReceiptStatusDto?> GetReceiptAsync(int receiptId, string accessToken, CancellationToken cancellationToken)
        => throw new NotSupportedException("ERP gateway does not support receipt lookup.");
}
