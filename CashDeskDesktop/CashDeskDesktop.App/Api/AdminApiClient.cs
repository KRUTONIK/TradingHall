using System.Globalization;
using System.Text;
using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Api;

public sealed class AdminApiClient
{
    private readonly CashDeskApiClient _api;

    internal AdminApiClient(CashDeskApiClient api)
    {
        _api = api;
    }

    public Task<List<AdminShiftDto>> GetShiftsAsync(
        DateTime? dateFrom = null,
        DateTime? dateTo = null,
        string? cashierLogin = null,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = BuildQuery(
            ("dateFrom", FormatDate(dateFrom)),
            ("dateTo", FormatDate(dateTo)),
            ("cashierLogin", cashierLogin),
            ("status", status));

        return _api.GetAsync<List<AdminShiftDto>>($"/api/admin/shifts{query}", cancellationToken);
    }

    public Task<AdminShiftDetailsDto> GetShiftDetailsAsync(string shiftId, CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<AdminShiftDetailsDto>($"/api/admin/shifts/{shiftId}", cancellationToken);
    }

    public Task<AdminReceiptDetailsDto> GetReceiptDetailsAsync(string localReceiptId, CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<AdminReceiptDetailsDto>($"/api/admin/receipts/{localReceiptId}", cancellationToken);
    }

    public Task<List<AdminReceiptDto>> GetReceiptsAsync(
        DateTime? dateFrom = null,
        DateTime? dateTo = null,
        string? cashierLogin = null,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = BuildQuery(
            ("dateFrom", FormatDate(dateFrom)),
            ("dateTo", FormatDate(dateTo)),
            ("cashierLogin", cashierLogin),
            ("status", status));

        return _api.GetAsync<List<AdminReceiptDto>>($"/api/admin/receipts{query}", cancellationToken);
    }

    public Task<List<AdminOperationLogDto>> GetOperationsAsync(
        DateTime? dateFrom = null,
        DateTime? dateTo = null,
        string? operationType = null,
        string? cashierLogin = null,
        string? localReceiptId = null,
        string? shiftId = null,
        CancellationToken cancellationToken = default)
    {
        var query = BuildQuery(
            ("dateFrom", FormatDate(dateFrom)),
            ("dateTo", FormatDate(dateTo)),
            ("operationType", operationType),
            ("cashierLogin", cashierLogin),
            ("localReceiptId", localReceiptId),
            ("shiftId", shiftId));

        return _api.GetAsync<List<AdminOperationLogDto>>($"/api/admin/operations{query}", cancellationToken);
    }

    public Task<AdminSummaryDto> GetSummaryAsync(
        DateTime? dateFrom = null,
        DateTime? dateTo = null,
        CancellationToken cancellationToken = default)
    {
        var query = BuildQuery(
            ("dateFrom", FormatDate(dateFrom)),
            ("dateTo", FormatDate(dateTo)));

        return _api.GetAsync<AdminSummaryDto>($"/api/admin/summary{query}", cancellationToken);
    }

    private static string? FormatDate(DateTime? value)
    {
        return value?.ToString("O", CultureInfo.InvariantCulture);
    }

    private static string BuildQuery(params (string Name, string? Value)[] values)
    {
        var builder = new StringBuilder();

        foreach (var (name, value) in values)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            builder.Append(builder.Length == 0 ? '?' : '&');
            builder.Append(Uri.EscapeDataString(name));
            builder.Append('=');
            builder.Append(Uri.EscapeDataString(value));
        }

        return builder.ToString();
    }
}
