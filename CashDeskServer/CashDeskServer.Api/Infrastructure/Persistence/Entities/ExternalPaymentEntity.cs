namespace CashDeskServer.Api.Infrastructure.Persistence.Entities;

public sealed class ExternalPaymentEntity
{
    public int Id { get; set; }
    public string LocalReceiptId { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string ProviderPaymentId { get; set; } = string.Empty;
    public string? ProviderPaymentIntentId { get; set; }
    public string Status { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "RUB";
    public string? ConfirmationUrl { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? LastError { get; set; }
    public LocalReceiptEntity? Receipt { get; set; }
}
