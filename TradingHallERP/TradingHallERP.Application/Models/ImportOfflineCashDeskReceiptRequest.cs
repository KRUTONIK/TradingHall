namespace TradingHallERP.Application.Models;

public sealed record ImportOfflineCashDeskReceiptRequest(
    string DeviceCode,
    decimal InitialAmount,
    decimal FinalAmount,
    string WorkstationCode,
    IReadOnlyCollection<SaleItemDto> Items,
    string? LocalReceiptId = null,
    string? CashierLogin = null,
    string? CashierName = null,
    string? ShiftId = null,
    string? CustomerPhone = null,
    string? PaymentType = null,
    decimal? PaidAmount = null,
    DateTime? PaidAt = null,
    IReadOnlyCollection<ConfirmReceiptPaymentDto>? Payments = null,
    bool IsOfflineReceipt = true,
    bool LoyaltyApplied = false,
    DateTime? CreatedAt = null,
    string? CorrelationId = null);
