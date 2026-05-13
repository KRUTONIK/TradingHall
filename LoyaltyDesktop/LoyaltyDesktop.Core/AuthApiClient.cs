using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed class AuthApiClient : IAuthApiClient
{
    private readonly HttpClient _httpClient;
    public AuthApiClient(HttpClient httpClient) => _httpClient = httpClient;

    public async Task<CashierLoginResultModel> LoginCashierAsync(string login, string password, CancellationToken cancellationToken)
        => await (await _httpClient.PostAsJsonAsync("api/auth/cashiers/login", new { login, password }, cancellationToken)).ReadOrThrowAsync<CashierLoginResultModel>();
}
