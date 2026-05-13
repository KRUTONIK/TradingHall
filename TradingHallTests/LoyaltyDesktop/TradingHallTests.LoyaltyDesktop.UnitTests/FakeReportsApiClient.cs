using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

internal sealed class FakeReportsApiClient : IReportsApiClient
{
    public Task<IReadOnlyCollection<BuyerActivityReportRowModel>> GetBuyerActivityAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<BuyerActivityReportRowModel>>(new[] { new BuyerActivityReportRowModel(1, "Иван Иванов", "+79990001122", 475m, 3, 75m, 50m) });

    public Task<string> ExportBuyerActivityCsvAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
        => Task.FromResult("Id;Имя;Телефон;Баланс бонусов;Количество покупок;Начислено бонусов;Списано бонусов\n1;Иван Иванов;+79990001122;475;3;75;50\n");
}
