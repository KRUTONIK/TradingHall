namespace CashDeskServer.Api.Infrastructure.Persistence.Entities;

public sealed class CashShiftEntity
{
    public int Id { get; set; }
    public string ShiftId { get; set; } = string.Empty;
    public string? CashierLogin { get; set; }
    public string? CashierName { get; set; }
    public string WorkstationCode { get; set; } = string.Empty;
    public DateTime OpenedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string Status { get; set; } = "Open";
    public int TotalReceipts { get; set; }
    public decimal TotalAmount { get; set; }
}
