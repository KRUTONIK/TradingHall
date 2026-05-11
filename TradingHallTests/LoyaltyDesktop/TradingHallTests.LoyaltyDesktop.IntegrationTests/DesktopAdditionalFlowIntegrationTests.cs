using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

public sealed class DesktopAdditionalFlowIntegrationTests
{
    [Fact]
    public async Task Manager_should_be_able_to_load_reports_catalog_and_adjust_balance()
    {
        var env = new DesktopFakeEnvironment();
        await env.Auth.LoginAsync("manager", "manager123", CancellationToken.None);

        var report = await env.Reports.GetBuyerActivityAsync(null, null, CancellationToken.None);
        var catalog = await env.LoyaltySettings.GetCatalogAsync(CancellationToken.None);
        var adjusted = await env.CustomerCards.AdjustBalanceAsync("+79990001122", 25m, "Премия", CancellationToken.None);

        Assert.NotEmpty(report);
        Assert.NotEmpty(catalog);
        Assert.Equal(525m, adjusted.BonusBalance);
    }

    [Fact]
    public async Task Rolled_back_sale_should_not_change_balance_or_history()
    {
        var env = new DesktopFakeEnvironment();
        await env.Auth.LoginAsync("manager", "manager123", CancellationToken.None);

        var before = await env.CustomerCards.SearchAsync("+79990001122", CancellationToken.None);

        var calculation = await env.PurchaseWorkflow.CalculateAsync(
            new LoyaltyDesktop.Core.CalculatePurchaseRequestModel(
                "WS-01",
                "+79990001122",
                1000m,
                null,
                50m,
                "WS-01",
                new[] { new LoyaltyDesktop.Core.PurchaseItemInput(1, 1m, 1000m) }),
            CancellationToken.None);

        var rollback = await env.PurchaseWorkflow.RollbackAsync(calculation.ReceiptId, "WS-01", "Не оплачено", CancellationToken.None);
        var after = await env.CustomerCards.SearchAsync("+79990001122", CancellationToken.None);
        var history = await env.CustomerCards.GetHistoryAsync("+79990001122", CancellationToken.None);

        Assert.Equal("RolledBack", rollback.Status);
        Assert.Equal(before.BonusBalance, after.BonusBalance);
        Assert.Empty(history);
    }
}
