using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Common.Validation;
using LoyaltyServer.Application.Models;

namespace LoyaltyServer.Application.Services;

public sealed class DesktopGatewayService
{
    private readonly ITradingHallErpClient _erpGateway;

    public DesktopGatewayService(ITradingHallErpClient erpGateway)
    {
        _erpGateway = erpGateway;
    }

    public Task<IReadOnlyCollection<ProductReferenceDto>> GetProductsAsync(string accessToken, CancellationToken cancellationToken)
        => _erpGateway.GetProductsAsync(EnsureToken(accessToken), cancellationToken);

    public Task<IReadOnlyCollection<CategoryReferenceDto>> GetCategoriesAsync(string accessToken, CancellationToken cancellationToken)
        => _erpGateway.GetCategoriesAsync(EnsureToken(accessToken), cancellationToken);

    public Task<EnsureWorkstationResponse> EnsureWorkstationAsync(EnsureWorkstationRequest request, string accessToken, CancellationToken cancellationToken)
    {
        request.EnsureValid();
        _ = EnsureToken(accessToken);
        return _erpGateway.AttachWorkstationAsync(request.WorkstationCode, request.MachineName, cancellationToken);
    }

    public Task<CalculateReceiptResult> CalculateAsync(DesktopCalculateReceiptRequest request, string accessToken, CancellationToken cancellationToken)
    {
        request.EnsureValid();
        return _erpGateway.CalculateReceiptAsync(request, EnsureToken(accessToken), cancellationToken);
    }

    public Task<WorkflowResult> ConfirmAsync(DesktopConfirmReceiptRequest request, string accessToken, CancellationToken cancellationToken)
    {
        request.EnsureValid();
        return _erpGateway.ConfirmReceiptAsync(request, EnsureToken(accessToken), cancellationToken);
    }

    public Task<WorkflowResult> RollbackAsync(DesktopRollbackReceiptRequest request, string accessToken, CancellationToken cancellationToken)
    {
        request.EnsureValid();
        return _erpGateway.RollbackReceiptAsync(request, EnsureToken(accessToken), cancellationToken);
    }

    public async Task<ReceiptStatusDto> GetReceiptAsync(int receiptId, string accessToken, CancellationToken cancellationToken)
    {
        ValidationRules.Positive(receiptId, "Идентификатор чека обязателен.");
        return await _erpGateway.GetReceiptAsync(receiptId, EnsureToken(accessToken), cancellationToken)
            ?? throw new NotFoundException("receipt_not_found", "Чек не найден.");
    }

    private static string EnsureToken(string accessToken)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            throw new UnauthorizedExceptionEx("Нет токена для обращения к ERP.");
        }

        return accessToken.Trim();
    }
}
