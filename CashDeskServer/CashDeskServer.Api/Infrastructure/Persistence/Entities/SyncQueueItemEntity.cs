namespace CashDeskServer.Api.Infrastructure.Persistence.Entities;

public sealed class SyncQueueItemEntity
{
    public int Id { get; set; }
    public string LocalReceiptId { get; set; } = string.Empty;
    public string OperationType { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public int TryCount { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastTryAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
