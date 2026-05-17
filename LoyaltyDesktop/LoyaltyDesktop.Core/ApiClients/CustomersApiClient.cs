using System.Net.Http.Json;

namespace LoyaltyDesktop.Core.ApiClients;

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

    public async Task<IReadOnlyCollection<CustomerHistoryItemModel>> GetHistoryAsync(string phone, string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync(BuildHistoryUrl(phone, fromUtc, toUtc), cancellationToken)).ReadOrThrowAsync<List<CustomerHistoryItemModel>>();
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

    private static string BuildHistoryUrl(string phone, DateTime? fromUtc, DateTime? toUtc)
    {
        var path = $"api/customers/{Uri.EscapeDataString(phone)}/history";
        var query = new List<string>();
        if (fromUtc.HasValue) query.Add($"from={Uri.EscapeDataString(fromUtc.Value.ToString("O"))}");
        if (toUtc.HasValue) query.Add($"to={Uri.EscapeDataString(toUtc.Value.ToString("O"))}");
        return query.Count == 0 ? path : $"{path}?{string.Join("&", query)}";
    }
}
