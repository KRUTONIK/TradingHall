namespace LoyaltyDesktop.Core.Reports;

public sealed class ReportsService
{
    private readonly IReportsApiClient _reportsApi;
    private readonly SessionContext _session;
    private readonly InputValidator _validator;

    public ReportsService(IReportsApiClient reportsApi, SessionContext session)
        : this(reportsApi, session, new InputValidator())
    {
    }

    public ReportsService(IReportsApiClient reportsApi, SessionContext session, InputValidator validator)
    {
        _reportsApi = reportsApi;
        _session = session;
        _validator = validator;
    }

    public Task<IReadOnlyCollection<BuyerActivityReportRowModel>> BuildBuyerActivityReportAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken ct)
    {
        ValidatePeriod(fromUtc, toUtc);
        return _reportsApi.GetBuyerActivityAsync(Token(), fromUtc, toUtc, ct);
    }

    public Task<IReadOnlyCollection<BuyerActivityReportRowModel>> GetBuyerActivityAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken ct)
        => BuildBuyerActivityReportAsync(fromUtc, toUtc, ct);

    public Task<string> ExportCsvAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken ct)
    {
        ValidatePeriod(fromUtc, toUtc);
        return _reportsApi.ExportBuyerActivityCsvAsync(Token(), fromUtc, toUtc, ct);
    }

    private void ValidatePeriod(DateTime? fromUtc, DateTime? toUtc)
    {
        if (fromUtc.HasValue && toUtc.HasValue)
            _validator.ValidateReportPeriod(fromUtc.Value, toUtc.Value);
    }

    private string Token() => _session.CurrentToken?.AccessToken ?? throw new InvalidOperationException("Нет активной сессии.");
}
