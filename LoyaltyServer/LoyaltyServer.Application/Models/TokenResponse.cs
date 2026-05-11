namespace LoyaltyServer.Application.Models;

public sealed record TokenResponse(string AccessToken, DateTime ExpiresAt, string Role)
{
    public string? ActorId { get; init; }
    public string? DisplayName { get; init; }
}
