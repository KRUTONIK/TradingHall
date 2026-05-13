namespace CashDeskServer.Api.Infrastructure.Persistence.Entities;

public sealed class LocalReceiptPaymentEntity
{
    public int Id { get; set; }
    public string LocalReceiptId { get; set; } = string.Empty;
    public string PaymentType { get; set; } = string.Empty;
    public string? CertificateCode { get; set; }
    public decimal Amount { get; set; }
    public DateTime PaidAt { get; set; }
    public LocalReceiptEntity? Receipt { get; set; }
}
