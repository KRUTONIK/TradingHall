using LoyaltyDesktop.Core;
using System.Text;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

internal sealed class DesktopReportsApi(DesktopCustomersApi customersApi) : IReportsApiClient
{
    public async Task<IReadOnlyCollection<BuyerActivityReportRowModel>> GetBuyerActivityAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        var customer = await customersApi.GetByPhoneAsync("+79990001122", token, cancellationToken);
        var history = await customersApi.GetHistoryAsync(customer.Phone, token, cancellationToken);
        if (fromUtc.HasValue) history = history.Where(x => x.CreatedAt >= fromUtc.Value).ToList();
        if (toUtc.HasValue) history = history.Where(x => x.CreatedAt < toUtc.Value).ToList();
        return new[]
        {
            new BuyerActivityReportRowModel(
                customer.Id,
                customer.Name,
                customer.Phone,
                customer.BonusBalance,
                history.Select(x => x.PurchaseId).Where(x => x.HasValue).Distinct().Count(),
                history.Where(x => x.Amount > 0).Sum(x => x.Amount),
                history.Where(x => x.Amount < 0).Sum(x => -x.Amount))
        };
    }

    public async Task<string> ExportBuyerActivityCsvAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        var rows = await GetBuyerActivityAsync(token, fromUtc, toUtc, cancellationToken);
        var builder = new StringBuilder();
        builder.AppendLine("Id;Имя;Телефон;Баланс бонусов;Количество покупок;Начислено бонусов;Списано бонусов");
        foreach (var row in rows)
            builder.AppendLine($"{row.Id};{row.Name};{row.Phone};{row.BonusBalance};{row.PurchasesCount};{row.EarnedBonuses};{row.SpentBonuses}");
        return builder.ToString();
    }
}
