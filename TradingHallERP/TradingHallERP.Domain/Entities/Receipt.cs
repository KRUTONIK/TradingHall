namespace TradingHallERP.Domain.Entities;

public sealed class Receipt
{
    public int Id { get; set; }
    public string Status { get; set; } = "Draft";
    public string DeviceCode { get; set; } = string.Empty;
    public decimal InitialAmount { get; set; }
    public decimal FinalAmount { get; set; }
    public decimal RequestedBonuses { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? CustomerPhoneSnapshot { get; set; }
    public string? TerminalInfoJson { get; set; }
    public string? CouponPrintJson { get; set; }
    public bool IsOfflineReceipt { get; set; }
    public bool LoyaltyApplied { get; set; } = true;
    public string? SourceLocalReceiptId { get; set; }
    public ICollection<ReceiptItem> Items { get; set; } = new List<ReceiptItem>();
    public ICollection<ReceiptPayment> Payments { get; set; } = new List<ReceiptPayment>();
}
