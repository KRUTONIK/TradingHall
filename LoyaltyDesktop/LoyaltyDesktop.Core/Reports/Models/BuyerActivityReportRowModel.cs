
namespace LoyaltyDesktop.Core.Reports.Models;

public sealed record BuyerActivityReportRowModel(int Id, string Name, string Phone, decimal BonusBalance, int PurchasesCount, decimal EarnedBonuses, decimal SpentBonuses);
