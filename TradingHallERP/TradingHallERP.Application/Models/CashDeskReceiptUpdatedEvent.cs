namespace TradingHallERP.Application.Models;

public sealed record CashDeskReceiptUpdatedEvent(
    string MessageId,
    string CorrelationId,
    int ReceiptId,
    string WorkstationCode,
    string Status,
    DateTime UpdatedAt,
    decimal InitialAmount,
    decimal FinalAmount,
    decimal SpentBonuses,
    decimal EarnedBonuses,
    decimal DiscountAmount,
    TerminalInfoDto? TerminalInfo,
    CouponPrintDto? CouponPrint,
    IReadOnlyCollection<int>? AppliedOfferIds,
    string? ErrorMessage);
