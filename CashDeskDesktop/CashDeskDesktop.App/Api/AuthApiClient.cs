using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Api;

public sealed class AuthApiClient
{
    private readonly CashDeskApiClient _api;

    internal AuthApiClient(CashDeskApiClient api)
    {
        _api = api;
    }

    public async Task<LoginResponse> LoginAsync(string login, string password, CancellationToken cancellationToken = default)
    {
        var response = await _api.PostAsync<LoginResponse>(
            "/api/auth/login-cashier",
            new LoginRequest { Login = login, Password = password },
            cancellationToken);

        _api.SetBearerToken(response.AccessToken);
        return response;
    }
}
