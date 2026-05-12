using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

internal sealed class FakeSalesApiClient : ISalesApiClient
{
    public string ReceiptStatus { get; set; } = "Calculated";
    public Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, string machineName, string token, CancellationToken cancellationToken)
        => Task.FromResult(new EnsureWorkstationModel(workstationCode, $"queue.{workstationCode}", true));

    public Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, string token, CancellationToken cancellationToken)
    {
        var discount = 150m;
        var spent = request.RequestedBonuses;
        return Task.FromResult(new PurchaseLoyaltyResultModel(101, "Calculated", request.InitialAmount - discount - spent, spent, 25m, discount, new TerminalInfoModel("Иван Иванов", request.CustomerPhone, 500m, "Скидки применены"), null, new[] { 1, 2 }));
    }

    public Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, string token, CancellationToken cancellationToken)
        => Task.FromResult(new WorkflowOperationModel(receiptId, "Confirmed", "Покупка подтверждена.", new CouponModel("NEXT100", "Скидка 100 рублей", DateTime.UtcNow.AddDays(14))));

    public Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, string token, CancellationToken cancellationToken)
        => Task.FromResult(new WorkflowOperationModel(receiptId, "RolledBack", $"Откат выполнен: {reason}"));

    public Task<ReceiptStatusModel> GetReceiptAsync(int receiptId, string token, CancellationToken cancellationToken)
        => Task.FromResult(new ReceiptStatusModel(receiptId, ReceiptStatus, "POS-01", 1000m, 800m, 50m, "+79990001122", null, null));
}
