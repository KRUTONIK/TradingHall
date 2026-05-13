namespace LoyaltyDesktop.App.Forms.Purchases.Models;

internal sealed record PurchaseEnvelopeItem(int ProductId, decimal Quantity, decimal Price, int? CategoryId);
