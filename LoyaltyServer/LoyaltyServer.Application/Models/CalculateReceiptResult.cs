namespace LoyaltyServer.Application.Models;

public sealed record CalculateReceiptResult(
    int ReceiptId,
    string Status,
    decimal FinalAmount,
    decimal SpentBonuses,
    decimal EarnedBonuses,
    decimal DiscountAmount,
    TerminalInfoDto? TerminalInfo,
    CouponPrintDto? CouponPrint,
    IReadOnlyCollection<int> AppliedOfferIds,
    IReadOnlyCollection<string>? Warnings = null);
