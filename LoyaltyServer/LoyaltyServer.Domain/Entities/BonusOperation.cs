namespace LoyaltyServer.Domain.Entities;

public sealed class BonusOperation
{
    public Guid Id { get; set; }
    public int CustomerId { get; set; }
    public int? PurchaseId { get; set; }
    public string OperationType { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal BalanceBefore { get; set; }
    public decimal BalanceAfter { get; set; }
    public string Source { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? PerformedBy { get; set; }
    public string? PerformedRole { get; set; }
    public DateTime CreatedAt { get; set; }
}
