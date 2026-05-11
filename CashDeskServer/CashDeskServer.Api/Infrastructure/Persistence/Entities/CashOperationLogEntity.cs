namespace CashDeskServer.Api.Infrastructure.Persistence.Entities;

public sealed class CashOperationLogEntity
{
    public int Id { get; set; }
    public string OperationId { get; set; } = string.Empty;
    public string? ShiftId { get; set; }
    public string? LocalReceiptId { get; set; }
    public string OperationType { get; set; } = string.Empty;
    public string? ActorLogin { get; set; }
    public string? ActorName { get; set; }
    public string? ActorRole { get; set; }
    public string? WorkstationCode { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? DetailsJson { get; set; }
    public DateTime CreatedAt { get; set; }
}
