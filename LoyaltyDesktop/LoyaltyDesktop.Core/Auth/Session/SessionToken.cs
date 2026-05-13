
namespace LoyaltyDesktop.Core.Auth.Session;

public sealed record SessionToken(string AccessToken, DateTime ExpiresAt, string Role, string? Login = null)
{
    public string? ActorId { get; init; }
    public string? DisplayName { get; init; }
}
