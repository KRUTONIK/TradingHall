namespace LoyaltyServer.Application.Models;

public sealed record CustomerBonusHistoryItemDto(
    Guid Id,
    int CustomerId,
    int? PurchaseId,
    string OperationType,
    decimal Amount,
    decimal BalanceBefore,
    decimal BalanceAfter,
    string Source,
    string Description,
    string? PerformedBy,
    string? PerformedRole,
    DateTime CreatedAt);
