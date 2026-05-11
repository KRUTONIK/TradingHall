namespace TradingHallERP.Application.Models;

public sealed record LoyaltyRollbackCommand(int ReceiptId, string WorkstationCode, string Reason);
