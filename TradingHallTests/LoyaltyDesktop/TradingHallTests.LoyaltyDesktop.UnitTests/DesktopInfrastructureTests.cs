using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class DesktopInfrastructureTests
{
    [Fact]
    public void DesktopClientOptions_should_build_default_queue_and_routing_keys()
    {
        var options = new DesktopClientOptions { WorkstationCode = "WS-77" };

        Assert.Equal("desktop.receipts.WS-77", options.GetPurchaseInboxQueueName());
        Assert.Equal("desktop.WS-77", options.GetPurchaseInboxRoutingKey());
        Assert.Equal("cashdesk.calculations", options.GetCalculationRoutingKey());
    }

    [Fact]
    public void DesktopClientOptions_should_respect_explicit_queue_and_routing_overrides()
    {
        var options = new DesktopClientOptions
        {
            WorkstationCode = "WS-77",
            PurchaseInboxQueueName = "queue.custom",
            PurchaseInboxRoutingKey = "desktop.custom",
            CalculationRoutingKey = "cashdesk.custom"
        };

        Assert.Equal("queue.custom", options.GetPurchaseInboxQueueName());
        Assert.Equal("desktop.custom", options.GetPurchaseInboxRoutingKey());
        Assert.Equal("cashdesk.custom", options.GetCalculationRoutingKey());
    }

    [Fact]
    public void SessionContext_should_track_authentication_state()
    {
        var session = new SessionContext();
        Assert.False(session.IsAuthenticated);

        session.Set(new SessionToken("abc", DateTime.UtcNow.AddMinutes(30), "Manager", "manager"));
        Assert.True(session.IsAuthenticated);
        Assert.Equal("Manager", session.Role);

        session.Clear();
        Assert.False(session.IsAuthenticated);
        Assert.Equal(string.Empty, session.Role);
    }

    [Fact]
    public async Task FileTokenStore_should_roundtrip_and_clear_token()
    {
        var path = Path.Combine(Path.GetTempPath(), $"desktop-token-{Guid.NewGuid():N}.json");
        var store = new FileTokenStore(path);
        var token = new SessionToken("desktop-token", DateTime.UtcNow.AddMinutes(10), "Cashier", "cashier");

        await store.SaveAsync(token, CancellationToken.None);
        var loaded = await store.LoadAsync(CancellationToken.None);
        await store.ClearAsync(CancellationToken.None);
        var cleared = await store.LoadAsync(CancellationToken.None);

        Assert.NotNull(loaded);
        Assert.Equal("desktop-token", loaded!.AccessToken);
        Assert.Null(cleared);
    }
}
