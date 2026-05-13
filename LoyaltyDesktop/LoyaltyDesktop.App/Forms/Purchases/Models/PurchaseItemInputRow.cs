namespace LoyaltyDesktop.App.Forms.Purchases.Models;

internal sealed class PurchaseItemInputRow
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public int CategoryId { get; set; }
}
