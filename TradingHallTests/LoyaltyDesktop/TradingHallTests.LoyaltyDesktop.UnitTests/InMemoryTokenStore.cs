using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

internal sealed class InMemoryTokenStore : ITokenStore
{
    public SessionToken? Token { get; private set; }
    public Task SaveAsync(SessionToken token, CancellationToken cancellationToken) { Token = token; return Task.CompletedTask; }
    public Task<SessionToken?> LoadAsync(CancellationToken cancellationToken) => Task.FromResult(Token);
    public Task ClearAsync(CancellationToken cancellationToken) { Token = null; return Task.CompletedTask; }
}
