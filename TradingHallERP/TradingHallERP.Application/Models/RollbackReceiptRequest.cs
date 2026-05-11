namespace TradingHallERP.Application.Models;

public sealed record RollbackReceiptRequest(int ReceiptId, string WorkstationCode, string Reason, string? CorrelationId = null);
