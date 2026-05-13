using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed class CustomersApiClient : ICustomersApiClient
{
    private readonly HttpClient _client;
    public CustomersApiClient(HttpClient client) => _client = client;

    public async Task<CustomerCardModel> RegisterAsync(string phone, string name, CancellationToken cancellationToken)
        => await (await _client.PostAsJsonAsync("api/customers/register", new { phone, name }, cancellationToken)).ReadOrThrowAsync<CustomerCardModel>();

    public async Task<CustomerCardModel> GetByPhoneAsync(string phone, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync($"api/customers/by-phone/{Uri.EscapeDataString(phone)}", cancellationToken)).ReadOrThrowAsync<CustomerCardModel>();
    }

    public async Task<IReadOnlyCollection<CustomerHistoryItemModel>> GetHistoryAsync(string phone, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync($"api/customers/{Uri.EscapeDataString(phone)}/history", cancellationToken)).ReadOrThrowAsync<List<CustomerHistoryItemModel>>();
    }

    public async Task<OperationMessageModel> RequestPhoneChangeAsync(string oldPhone, string name, string newPhone, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/customers/change-phone/request", new { oldPhone, name, newPhone }, cancellationToken)).ReadOrThrowAsync<OperationMessageModel>();
    }

    public async Task<CustomerCardModel> ConfirmPhoneChangeAsync(string oldPhone, string name, string newPhone, string code, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/customers/change-phone/confirm", new { oldPhone, name, newPhone, code }, cancellationToken)).ReadOrThrowAsync<CustomerCardModel>();
    }

    public async Task<TerminalInfoModel> GetTerminalInfoAsync(string phone, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync($"api/terminal/{Uri.EscapeDataString(phone)}", cancellationToken)).ReadOrThrowAsync<TerminalInfoModel>();
    }

    public async Task<CustomerCardModel> AdjustBalanceAsync(string phone, decimal delta, string reason, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/customers/adjust-balance", new { phone, delta, reason }, cancellationToken)).ReadOrThrowAsync<CustomerCardModel>();
    }
}
