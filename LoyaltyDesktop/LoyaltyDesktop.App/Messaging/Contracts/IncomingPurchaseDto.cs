namespace LoyaltyDesktop.App.Messaging.Contracts;

internal sealed class IncomingPurchaseDto
{
    public int ReceiptId { get; set; }
    public string? DeviceCode { get; set; }
    public string? WorkstationCode { get; set; }
    public decimal InitialAmount { get; set; }
    public List<IncomingPurchaseItemDto>? Items { get; set; }
}
