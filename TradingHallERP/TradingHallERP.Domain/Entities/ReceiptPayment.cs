namespace TradingHallERP.Domain.Entities;

public sealed class ReceiptPayment
{
    public int Id { get; set; }
    public int ReceiptId { get; set; }
    public Receipt? Receipt { get; set; }
    public string PaymentType { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime PaidAt { get; set; }
    public string? CertificateCode { get; set; }
    public string? ExternalProvider { get; set; }
    public string? ExternalPaymentId { get; set; }
}
