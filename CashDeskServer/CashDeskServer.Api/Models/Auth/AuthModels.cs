namespace CashDeskServer.Api.Models.Auth;

public sealed record LoginCashierRequest(string Login, string Password);

public sealed record CashierLoginResponse(string AccessToken, DateTime ExpiresAt, string Role)
{
    public string? ActorId { get; init; }
    public string? DisplayName { get; init; }
}
