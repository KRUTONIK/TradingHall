namespace CashDeskServer.Api.Infrastructure.Persistence.Entities;

public sealed class LocalEmailReceiptLogEntity
{
    public int Id { get; set; }
    public string LocalReceiptId { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string DocumentType { get; set; } = string.Empty;
    public string? AttachmentFileName { get; set; }
    public string? MessageId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
}
