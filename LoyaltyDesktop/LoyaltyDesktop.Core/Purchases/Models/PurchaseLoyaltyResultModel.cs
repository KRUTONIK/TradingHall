namespace LoyaltyDesktop.Core.Purchases.Models;

public sealed record PurchaseLoyaltyResultModel(
    int ReceiptId,
    string Status,
    decimal FinalAmount,
    decimal SpentBonuses,
    decimal EarnedBonuses,
    decimal DiscountAmount,
    TerminalInfoModel? TerminalInfo,
    CouponModel? CouponPrint,
    IReadOnlyCollection<int> AppliedOfferIds,
    IReadOnlyCollection<string>? Warnings = null);
