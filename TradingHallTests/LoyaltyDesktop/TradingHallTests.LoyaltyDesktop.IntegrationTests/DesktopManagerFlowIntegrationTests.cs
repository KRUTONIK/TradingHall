using Xunit;
using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

public sealed class DesktopManagerFlowIntegrationTests
{
    [Fact]
    public async Task Manager_flow_should_load_reference_data_create_offer_and_build_report()
    {
        var env = new DesktopFakeEnvironment();
        await env.Auth.LoginAsync("manager", "manager123", CancellationToken.None);

        var products = await env.LoyaltySettings.GetProductsAsync(CancellationToken.None);
        var categories = await env.LoyaltySettings.GetCategoriesAsync(CancellationToken.None);
        var created = await env.LoyaltySettings.SaveOfferAsync(new PersonalOfferModel(0, "Active", "VIP100", 1, "VIP 100", "Для постоянного клиента", DateTime.UtcNow, DateTime.UtcNow.AddDays(10), "Fixed", 100m, "Fixed", 0m, "AllReceipt", null, null, 500m), CancellationToken.None);
        var report = await env.Reports.GetBuyerActivityAsync(null, null, CancellationToken.None);

        Assert.NotEmpty(products);
        Assert.NotEmpty(categories);
        Assert.True(created.Id > 0);
        Assert.Single(report);
    }

    [Fact]
    public async Task Manager_flow_should_archive_selected_offer()
    {
        var env = new DesktopFakeEnvironment();
        await env.Auth.LoginAsync("manager", "manager123", CancellationToken.None);

        var created = await env.LoyaltySettings.SaveOfferAsync(new PersonalOfferModel(0, "Active", "TEMP", 1, "Временная", null, DateTime.UtcNow, DateTime.UtcNow.AddDays(1), "Percent", 3m, "Fixed", 0m, "AllReceipt", null, null, 100m), CancellationToken.None);
        await env.LoyaltySettings.DeleteOfferAsync(created.Id, CancellationToken.None);
        var offers = await env.LoyaltySettings.GetRulesAsync("+79990001122", CancellationToken.None);

        Assert.DoesNotContain(offers, x => x.Id == created.Id);
    }
}
