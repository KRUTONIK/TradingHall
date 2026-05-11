namespace CashDeskServer.Api.Infrastructure.Persistence.Entities;

public sealed class LocalReceiptItemEntity
{
    public int Id { get; set; }
    public string LocalReceiptId { get; set; } = string.Empty;
    public int ProductId { get; set; }
    public string? ProductName { get; set; }
    public string? Barcode { get; set; }
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public decimal LineTotal { get; set; }
    public LocalReceiptEntity? Receipt { get; set; }
}
