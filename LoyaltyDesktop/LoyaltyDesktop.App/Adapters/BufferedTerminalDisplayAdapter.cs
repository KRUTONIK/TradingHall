using System.Text;
using LoyaltyDesktop.Core;

namespace LoyaltyDesktop.App.Adapters;

public sealed class BufferedTerminalDisplayAdapter : ITerminalDisplayAdapter
{
    public string LastText { get; private set; } = string.Empty;
    public void ShowCustomerSummary(string text) => LastText = text;
    public void ShowPurchasePreview(string text) => LastText = text;
    public void ShowSuccessMessage(string text) => LastText = text;
    public void Clear() => LastText = string.Empty;
}
