using Xunit;
using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class AuthenticationServiceTests
{
    [Fact]
    public async Task Login_should_store_session_token()
    {
        var session = new SessionContext();
        var store = new InMemoryTokenStore();
        var service = new AuthenticationService(new FakeAuthApiClient(), session, store, new InputValidator());

        var profile = await service.LoginAsync("cashier", "secret", CancellationToken.None);

        Assert.Equal("Cashier", profile.Role);
        Assert.True(session.IsAuthenticated);
        Assert.NotNull(store.Token);
    }

    [Fact]
    public async Task RestoreSession_should_restore_non_expired_token()
    {
        var session = new SessionContext();
        var store = new InMemoryTokenStore();
        await store.SaveAsync(new SessionToken("token", DateTime.UtcNow.AddMinutes(30), "Manager", "manager"), CancellationToken.None);
        var service = new AuthenticationService(new FakeAuthApiClient(), session, store, new InputValidator());

        var restored = await service.TryRestoreSessionAsync(CancellationToken.None);

        Assert.True(restored);
        Assert.Equal("Manager", session.Role);
    }
}
