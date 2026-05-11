using Xunit;
using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class ReportsServiceTests
{
    [Fact]
    public async Task ExportCsv_should_contain_header_and_customer_name()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("t", DateTime.UtcNow.AddHours(1), "Manager", "manager"));
        var service = new ReportsService(new FakeReportsApiClient(), session);
        var report = await service.GetBuyerActivityAsync(null, null, CancellationToken.None);

        var csv = await service.ExportCsvAsync(null, null, CancellationToken.None);

        Assert.Contains("Id;Имя;Телефон;Баланс бонусов", csv);
        Assert.Contains("Иван Иванов", csv);
    }
}
