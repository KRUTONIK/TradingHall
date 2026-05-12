using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public interface ITerminalDisplayAdapter
{
    void ShowCustomerSummary(string text);
    void ShowPurchasePreview(string text);
    void ShowSuccessMessage(string text);
    void Clear();
}
