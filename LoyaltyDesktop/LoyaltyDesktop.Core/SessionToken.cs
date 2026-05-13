using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record SessionToken(string AccessToken, DateTime ExpiresAt, string Role, string? Login = null)
{
    public string? ActorId { get; init; }
    public string? DisplayName { get; init; }
}
