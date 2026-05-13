
namespace LoyaltyDesktop.Core.Reports.Contracts;

public interface IReportsApiClient
{
    Task<IReadOnlyCollection<BuyerActivityReportRowModel>> GetBuyerActivityAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken);
    Task<string> ExportBuyerActivityCsvAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken);
}
