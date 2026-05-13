
namespace LoyaltyDesktop.Core.Auth.Contracts;

public interface ITokenStore
{
    Task SaveAsync(SessionToken token, CancellationToken cancellationToken);
    Task<SessionToken?> LoadAsync(CancellationToken cancellationToken);
    Task ClearAsync(CancellationToken cancellationToken);
}
