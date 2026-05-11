using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class CustomerCardManualOperationsTests
{
    [Fact]
    public async Task Adjust_balance_should_call_server_and_change_balance()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("t", DateTime.UtcNow.AddHours(1), "Cashier", "cashier"));
        var customersApi = new FakeCustomersApiClient();
        var service = new CustomerCardService(customersApi, new FakeOffersApiClient(), session, new InputValidator());

        var updated = await service.AdjustBalanceAsync("+79990001122", 25m, "Ручная корректировка", CancellationToken.None);

        Assert.Equal(525m, updated.BonusBalance);
    }
}
