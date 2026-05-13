using LoyaltyDesktop.Core;
using System.Text;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

internal sealed class DesktopSalesApi(DesktopCustomersApi customersApi, DesktopOffersApi offersApi) : ISalesApiClient
{
    private PurchaseLoyaltyResultModel? _lastResult;
    private string _status = "New";

    public Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, string machineName, string token, CancellationToken cancellationToken)
        => Task.FromResult(new EnsureWorkstationModel(workstationCode, $"queue.{workstationCode}", true));

    public Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, string token, CancellationToken cancellationToken)
    {
        var offers = offersApi.ForPhone(request.CustomerPhone);
        var discount = 0m;
        foreach (var offer in offers.Where(x => request.InitialAmount >= x.MinReceiptAmount))
        {
            var baseAmount = request.InitialAmount;
            discount += offer.DiscountType == "Percent" ? Math.Round(baseAmount * offer.DiscountValue / 100m, 2) : Math.Min(baseAmount, offer.DiscountValue);
        }
        discount = Math.Min(discount, request.InitialAmount);
        var earned = offers.Where(x => request.InitialAmount >= x.MinReceiptAmount).Sum(x => x.BonusAccrualType == "Percent" ? Math.Round(request.InitialAmount * x.BonusValue / 100m, 2) : x.BonusValue);
        var spent = Math.Min(request.RequestedBonuses, Math.Max(0m, request.InitialAmount - discount));
        _status = "Calculated";
        _lastResult = new PurchaseLoyaltyResultModel(501, "Calculated", request.InitialAmount - discount - spent, spent, earned, discount, new TerminalInfoModel("Иван Иванов", request.CustomerPhone, 500m, "Скидки применены"), null, offers.Select(x => x.Id).ToArray());
        return Task.FromResult(_lastResult);
    }

    public Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, string token, CancellationToken cancellationToken)
    {
        if (_lastResult is null) throw new InvalidOperationException("not_calculated");
        _status = "Confirmed";
        customersApi.ApplyPurchase("+79990001122", _lastResult.SpentBonuses, _lastResult.EarnedBonuses, 1);
        return Task.FromResult(new WorkflowOperationModel(receiptId, "Confirmed", "Покупка подтверждена.", new CouponModel("NEXT100", "Скидка 100 на следующую покупку", DateTime.UtcNow.AddDays(14))));
    }

    public Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, string token, CancellationToken cancellationToken)
    {
        _status = "RolledBack";
        return Task.FromResult(new WorkflowOperationModel(receiptId, "RolledBack", $"Операция отменена: {reason}"));
    }

    public Task<ReceiptStatusModel> GetReceiptAsync(int receiptId, string token, CancellationToken cancellationToken)
        => Task.FromResult(new ReceiptStatusModel(receiptId, _status, "POS-01", 1000m, _lastResult?.FinalAmount ?? 1000m, _lastResult?.SpentBonuses ?? 0m, "+79990001122", null, null));
}
