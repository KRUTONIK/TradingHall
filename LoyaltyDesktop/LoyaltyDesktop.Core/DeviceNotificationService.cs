using System.Globalization;
using System.Text;

namespace LoyaltyDesktop.Core;

public sealed class DeviceNotificationService
{
    private readonly ITerminalDisplayAdapter _adapter;

    public DeviceNotificationService(ITerminalDisplayAdapter adapter) => _adapter = adapter;

    public string ShowCustomerSummary(CustomerCardModel customer)
    {
        var text = $"{customer.Name} ({customer.Phone}) — бонусов: {customer.BonusBalance:0.##}";
        _adapter.ShowCustomerSummary(text);
        return text;
    }

    public string ShowCustomerSummary(TerminalInfoModel info)
    {
        var text = $"{info.CustomerName} ({info.CustomerPhone}) — бонусов: {info.BonusBalance:0.##}. {info.Message}";
        _adapter.ShowCustomerSummary(text);
        return text;
    }

    public string ShowPurchasePreview(PurchaseLoyaltyResultModel result)
    {
        var text = $"Итог: {result.FinalAmount:0.##}; Списано: {result.SpentBonuses:0.##}; Начислится: {result.EarnedBonuses:0.##}; Скидка: {result.DiscountAmount:0.##}";
        _adapter.ShowPurchasePreview(text);
        return text;
    }

    public string ShowPurchasePreview(TerminalInfoModel info, decimal finalAmount, decimal discountAmount)
    {
        var text = $"{info.Message}. Итог к оплате: {finalAmount:0.##}. Скидка: {discountAmount:0.##}. Баланс: {info.BonusBalance:0.##}";
        _adapter.ShowPurchasePreview(text);
        return text;
    }

    public string ShowSuccessMessage(string message)
    {
        _adapter.ShowSuccessMessage(message);
        return message;
    }

    public void ClearTerminal() => _adapter.Clear();
}
