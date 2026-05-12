using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record BuyerActivityReportRowModel(int Id, string Name, string Phone, decimal BonusBalance, int PurchasesCount, decimal EarnedBonuses, decimal SpentBonuses);
