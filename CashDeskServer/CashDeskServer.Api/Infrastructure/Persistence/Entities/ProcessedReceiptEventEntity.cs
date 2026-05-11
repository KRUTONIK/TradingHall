namespace CashDeskServer.Api.Infrastructure.Persistence.Entities;

public sealed class ProcessedReceiptEventEntity
{
    public int Id { get; set; }
    public string MessageId { get; set; } = string.Empty;
    public string? CorrelationId { get; set; }
    public string? LocalReceiptId { get; set; }
    public DateTime ProcessedAt { get; set; }
}
