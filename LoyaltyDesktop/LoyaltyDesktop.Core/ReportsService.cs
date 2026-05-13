using System.Globalization;
using System.Text;

namespace LoyaltyDesktop.Core;

public sealed class ReportsService
{
    private readonly IReportsApiClient _reportsApi;
    private readonly SessionContext _session;

    public ReportsService(IReportsApiClient reportsApi, SessionContext session)
    {
        _reportsApi = reportsApi;
        _session = session;
    }

    public Task<IReadOnlyCollection<BuyerActivityReportRowModel>> BuildBuyerActivityReportAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken ct)
        => _reportsApi.GetBuyerActivityAsync(Token(), fromUtc, toUtc, ct);

    public Task<IReadOnlyCollection<BuyerActivityReportRowModel>> GetBuyerActivityAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken ct)
        => BuildBuyerActivityReportAsync(fromUtc, toUtc, ct);

    public Task<string> ExportCsvAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken ct)
        => _reportsApi.ExportBuyerActivityCsvAsync(Token(), fromUtc, toUtc, ct);

    private string Token() => _session.CurrentToken?.AccessToken ?? throw new InvalidOperationException("Нет активной сессии.");
}
