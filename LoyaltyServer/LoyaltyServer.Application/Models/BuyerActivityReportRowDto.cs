namespace LoyaltyServer.Application.Models;

public sealed record BuyerActivityReportRowDto(
    int Id,
    string Name,
    string Phone,
    decimal BonusBalance,
    int PurchasesCount,
    decimal EarnedBonuses,
    decimal SpentBonuses);
