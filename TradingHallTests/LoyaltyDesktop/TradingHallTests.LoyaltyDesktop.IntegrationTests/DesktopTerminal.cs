using LoyaltyDesktop.Core;
using System.Text;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

internal sealed class DesktopTerminal : ITerminalDisplayAdapter
{
    public string LastText { get; private set; } = string.Empty;
    public void ShowCustomerSummary(string text) => LastText = text;
    public void ShowPurchasePreview(string text) => LastText = text;
    public void ShowSuccessMessage(string text) => LastText = text;
    public void Clear() => LastText = string.Empty;
}
