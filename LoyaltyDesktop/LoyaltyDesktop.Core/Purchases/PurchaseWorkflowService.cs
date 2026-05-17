
namespace LoyaltyDesktop.Core.Purchases;

public sealed class PurchaseWorkflowService
{
    private readonly ISalesApiClient _salesApi;
    private readonly IReceiptPrinterAdapter _printer;
    private readonly DesktopClientOptions _options;
    private readonly SessionContext _session;
    private readonly InputValidator _validator;

    public PurchaseWorkflowService(ISalesApiClient salesApi, IReceiptPrinterAdapter printer, DesktopClientOptions options, SessionContext session, InputValidator validator)
    {
        _salesApi = salesApi;
        _printer = printer;
        _options = options;
        _session = session;
        _validator = validator;
    }

    public Task<EnsureWorkstationModel> EnsureWorkstationAsync(CancellationToken ct)
        => _salesApi.EnsureWorkstationAsync(_options.WorkstationCode, _options.MachineName, Token(), ct);

    public Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, CancellationToken ct)
        => _salesApi.EnsureWorkstationAsync(workstationCode, _options.MachineName, Token(), ct);

    public Task<PurchaseLoyaltyResultModel> CalculatePurchaseAsync(string deviceCode, string? customerPhone, decimal initialAmount, string? couponCode, decimal requestedBonuses, IReadOnlyCollection<PurchaseItemInput> items, CancellationToken ct)
    {
        _validator.ValidateLoyaltyCalculation(deviceCode, initialAmount, requestedBonuses, items, customerPhone, _options.WorkstationCode);
        return _salesApi.CalculateAsync(new CalculatePurchaseRequestModel(deviceCode, customerPhone, initialAmount, couponCode, requestedBonuses, _options.WorkstationCode, items), Token(), ct);
    }

    public Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, CancellationToken ct)
    {
        _validator.ValidateLoyaltyCalculation(request.DeviceCode, request.InitialAmount, request.RequestedBonuses, request.Items, request.CustomerPhone, request.WorkstationCode);
        return _salesApi.CalculateAsync(request, Token(), ct);
    }

    public async Task<WorkflowOperationModel> ConfirmPurchaseAsync(int receiptId, CancellationToken ct)
    {
        var result = await _salesApi.ConfirmAsync(receiptId, _options.WorkstationCode, Token(), ct);
        if (result.CouponsToPrint.Count > 0)
            await _printer.PrintCouponsAsync(result.CouponsToPrint, ct);
        return result;
    }

    public Task<ReceiptStatusModel> GetReceiptStatusAsync(int receiptId, CancellationToken ct)
        => _salesApi.GetReceiptAsync(receiptId, Token(), ct);

    public async Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, CancellationToken ct)
    {
        var result = await _salesApi.ConfirmAsync(receiptId, workstationCode, Token(), ct);
        if (result.CouponsToPrint.Count > 0)
            await _printer.PrintCouponsAsync(result.CouponsToPrint, ct);
        return result;
    }

    public Task<WorkflowOperationModel> CancelPurchaseAsync(int receiptId, string reason, CancellationToken ct)
        => _salesApi.RollbackAsync(receiptId, _options.WorkstationCode, reason, Token(), ct);

    public Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, CancellationToken ct)
        => _salesApi.RollbackAsync(receiptId, workstationCode, reason, Token(), ct);

    private string Token() => _session.CurrentToken?.AccessToken ?? throw new InvalidOperationException("Нет активной сессии.");
}
