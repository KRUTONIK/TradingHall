using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public interface ITokenStore
{
    Task SaveAsync(SessionToken token, CancellationToken cancellationToken);
    Task<SessionToken?> LoadAsync(CancellationToken cancellationToken);
    Task ClearAsync(CancellationToken cancellationToken);
}
