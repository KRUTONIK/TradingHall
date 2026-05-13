
namespace LoyaltyDesktop.Core.Devices.Contracts;

public interface ITerminalDisplayAdapter
{
    void ShowCustomerSummary(string text);
    void ShowPurchasePreview(string text);
    void ShowSuccessMessage(string text);
    void Clear();
}
