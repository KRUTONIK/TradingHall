using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

public sealed class DesktopManualOperationsIntegrationTests
{
    [Fact]
    public async Task Cashier_should_adjust_balance_from_work_tab_manual_operations()
    {
        var env = new DesktopFakeEnvironment();
        await env.Auth.LoginAsync("cashier", "cashier123", CancellationToken.None);

        var before = await env.CustomerCards.SearchAsync("+79990001122", CancellationToken.None);
        var after = await env.CustomerCards.AdjustBalanceAsync(before.Phone, 30m, "Ручная корректировка", CancellationToken.None);

        Assert.Equal(before.BonusBalance + 30m, after.BonusBalance);
    }
}
