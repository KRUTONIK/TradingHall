namespace TradingHallERP.Domain.Entities;

public sealed class ReceiptItem
{
    public int ReceiptId { get; set; }
    public Receipt? Receipt { get; set; }
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
}
