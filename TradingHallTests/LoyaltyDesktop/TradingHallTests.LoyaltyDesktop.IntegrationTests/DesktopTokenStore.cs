using LoyaltyDesktop.Core;
using System.Text;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

internal sealed class DesktopTokenStore : ITokenStore
{
    private SessionToken? _token;
    public Task SaveAsync(SessionToken token, CancellationToken cancellationToken) { _token = token; return Task.CompletedTask; }
    public Task<SessionToken?> LoadAsync(CancellationToken cancellationToken) => Task.FromResult(_token);
    public Task ClearAsync(CancellationToken cancellationToken) { _token = null; return Task.CompletedTask; }
}
