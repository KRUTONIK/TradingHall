namespace CashDeskServer.Api.Infrastructure.Persistence.Entities;

public sealed class LocalReceiptPaymentEntity
{
    public int Id { get; set; }
    public string LocalReceiptId { get; set; } = string.Empty;
    public string PaymentType { get; set; } = string.Empty;
    public string? CertificateCode { get; set; }
    public decimal Amount { get; set; }
    public decimal? ReceivedAmount { get; set; }
    public decimal? ChangeAmount { get; set; }
    public decimal? BurnedAmount { get; set; }
    public string? ExternalProvider { get; set; }
    public string? ExternalPaymentId { get; set; }
    public DateTime PaidAt { get; set; }
    public LocalReceiptEntity? Receipt { get; set; }
}
