using Xunit;
using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class LoyaltySettingsServiceTests
{
    [Fact]
    public async Task Save_offer_should_work_for_admin()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("t", DateTime.UtcNow.AddHours(1), "Manager", "manager"));
        var api = new FakeOffersApiClient();
        var service = new LoyaltySettingsService(api, new FakeReferenceDataApiClient(), session, new RoleAccessService());

        var saved = await service.SaveOfferAsync(new PersonalOfferModel(0, "Active", "VIP", 1, "VIP", "desc", DateTime.UtcNow, DateTime.UtcNow.AddDays(10), "Percent", 5, "Fixed", 0, "AllReceipt", null, null, 0), CancellationToken.None);

        Assert.True(saved.Id > 0);
        Assert.Contains(api.Offers, x => x.Id == saved.Id);
    }

    [Fact]
    public async Task Save_offer_should_fail_for_cashier()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("t", DateTime.UtcNow.AddHours(1), "Cashier", "cashier"));
        var service = new LoyaltySettingsService(new FakeOffersApiClient(), new FakeReferenceDataApiClient(), session, new RoleAccessService());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveOfferAsync(new PersonalOfferModel(0, "Active", null, null, "X", null, DateTime.UtcNow, DateTime.UtcNow.AddDays(1), "Percent", 5, "Fixed", 0, "AllReceipt", null, null, 0), CancellationToken.None));
    }
}
