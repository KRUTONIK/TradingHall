namespace CashDeskServer.Api.Infrastructure.Persistence.Entities;

public sealed class LocalInvoiceEntity
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string LocalReceiptId { get; set; } = string.Empty;
    public int ErpReceiptId { get; set; }
    public string ShiftId { get; set; } = string.Empty;
    public string? CustomerPhone { get; set; }
    public string? CashierName { get; set; }
    public string WorkstationCode { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PrintedAt { get; set; }
    public string Status { get; set; } = "Created";
    public string InvoiceText { get; set; } = string.Empty;
}
