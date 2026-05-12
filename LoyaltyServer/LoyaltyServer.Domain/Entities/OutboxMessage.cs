namespace LoyaltyServer.Domain.Entities;

public sealed class OutboxMessage
{
    public Guid Id { get; set; }
    public string Exchange { get; set; } = string.Empty;
    public string RoutingKey { get; set; } = string.Empty;
    public string MessageType { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;
    public string WorkstationCode { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public int Attempts { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
}
