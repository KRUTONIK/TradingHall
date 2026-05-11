namespace LoyaltyServer.Domain.Entities;

public sealed class PurchaseProcessingState
{
    public int PurchaseId { get; set; }
    public string Status { get; set; } = "Pending";
    public string CorrelationId { get; set; } = string.Empty;
    public string WorkstationCode { get; set; } = string.Empty;
    public string? LastError { get; set; }
    public DateTime UpdatedAt { get; set; }
}
