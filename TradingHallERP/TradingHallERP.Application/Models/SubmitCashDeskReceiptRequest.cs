namespace TradingHallERP.Application.Models;

public sealed record SubmitCashDeskReceiptRequest(
    string DeviceCode,
    decimal InitialAmount,
    string WorkstationCode,
    string? CorrelationId,
    IReadOnlyCollection<SaleItemDto> Items,
    string? LocalReceiptId = null,
    string? CashierLogin = null,
    string? CashierName = null,
    string? ShiftId = null);
