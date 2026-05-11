namespace TradingHallERP.Domain.Entities;

public sealed class ReceiptWorkflowState
{
    public int Id { get; set; }
    public int ReceiptId { get; set; }
    public string State { get; set; } = "Pending";
    public string CorrelationId { get; set; } = string.Empty;
    public string WorkstationCode { get; set; } = string.Empty;
    public string? LastError { get; set; }
    public DateTime UpdatedAt { get; set; }
}
