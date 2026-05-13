using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed class ReportsApiClient : IReportsApiClient
{
    private readonly HttpClient _client;
    public ReportsApiClient(HttpClient client) => _client = client;

    public async Task<IReadOnlyCollection<BuyerActivityReportRowModel>> GetBuyerActivityAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync(BuildReportUrl("api/reports/customer-activity", fromUtc, toUtc), cancellationToken)).ReadOrThrowAsync<List<BuyerActivityReportRowModel>>();
    }

    public async Task<string> ExportBuyerActivityCsvAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        var response = await _client.GetAsync(BuildReportUrl("api/reports/customer-activity/export", fromUtc, toUtc), cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _ = await response.ReadOrThrowAsync<Dictionary<string, object>>();
        }
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    private static string BuildReportUrl(string path, DateTime? fromUtc, DateTime? toUtc)
    {
        var query = new List<string>();
        if (fromUtc.HasValue) query.Add($"from={Uri.EscapeDataString(fromUtc.Value.ToString("O"))}");
        if (toUtc.HasValue) query.Add($"to={Uri.EscapeDataString(toUtc.Value.ToString("O"))}");
        return query.Count == 0 ? path : $"{path}?{string.Join("&", query)}";
    }
}
