using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record PurchaseItemInput(int ProductId, decimal Quantity, decimal Price, int? CategoryId = null)
{
    public decimal Total => Quantity * Price;
}
