namespace LoyaltyServer.Application.Models;

public sealed record LoyaltyFailedEvent(int ReceiptId, string ErrorCode, string ErrorMessage);
