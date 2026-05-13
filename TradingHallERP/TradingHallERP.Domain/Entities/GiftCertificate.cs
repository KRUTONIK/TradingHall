namespace TradingHallERP.Domain.Entities;

public sealed class GiftCertificate
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public decimal InitialAmount { get; set; }
    public decimal Balance { get; set; }
    public string Status { get; set; } = "Active";
    public DateTime CreatedAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public string? LastReceiptId { get; set; }
}
