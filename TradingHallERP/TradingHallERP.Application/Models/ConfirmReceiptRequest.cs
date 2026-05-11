namespace TradingHallERP.Application.Models;

public sealed record ConfirmReceiptRequest(
    int ReceiptId,
    string WorkstationCode,
    string? CorrelationId = null,
    string? LocalReceiptId = null,
    string? PaymentType = null,
    decimal? PaidAmount = null,
    decimal? FinalAmount = null,
    DateTime? PaidAt = null,
    string? CashierLogin = null,
    string? CashierName = null);
