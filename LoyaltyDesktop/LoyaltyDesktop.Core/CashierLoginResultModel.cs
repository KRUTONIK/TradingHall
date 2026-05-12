using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record CashierLoginResultModel(string AccessToken, DateTime ExpiresAt, string Role)
{
    public string? ActorId { get; init; }
    public string? DisplayName { get; init; }
}
