namespace LoyaltyDesktop.App.Messaging.Contracts;

internal sealed class IncomingPurchaseItemDto
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public int? CategoryId { get; set; }
}
