
namespace LoyaltyDesktop.Core.Purchases.Models;

public sealed record PurchaseItemInput(int ProductId, decimal Quantity, decimal Price, int? CategoryId = null)
{
    public decimal Total => Quantity * Price;
}
