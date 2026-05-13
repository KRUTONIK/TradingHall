
namespace LoyaltyDesktop.Core.Auth.Models;

public sealed record CashierLoginResultModel(string AccessToken, DateTime ExpiresAt, string Role)
{
    public string? ActorId { get; init; }
    public string? DisplayName { get; init; }
}
