using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

internal sealed class SpyReportsApiClient : IReportsApiClient
{
    public int ReportCalls { get; private set; }
    public int ExportCalls { get; private set; }
    public string? LastToken { get; private set; }
    public DateTime? LastFrom { get; private set; }
    public DateTime? LastTo { get; private set; }

    public Task<IReadOnlyCollection<BuyerActivityReportRowModel>> GetBuyerActivityAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        ReportCalls++;
        return Task.FromResult<IReadOnlyCollection<BuyerActivityReportRowModel>>(Array.Empty<BuyerActivityReportRowModel>());
    }

    public Task<string> ExportBuyerActivityCsvAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        ExportCalls++;
        LastToken = token;
        LastFrom = fromUtc;
        LastTo = toUtc;
        return Task.FromResult("server-csv");
    }
}
