using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Api;

public sealed class AdminApiClient
{
    private readonly CashDeskApiClient _api;

    internal AdminApiClient(CashDeskApiClient api)
    {
        _api = api;
    }

    public Task<List<AdminShiftDto>> GetShiftsAsync(CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<List<AdminShiftDto>>("/api/admin/shifts", cancellationToken);
    }

    public Task<AdminShiftDetailsDto> GetShiftDetailsAsync(string shiftId, CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<AdminShiftDetailsDto>($"/api/admin/shifts/{shiftId}", cancellationToken);
    }

    public Task<AdminReceiptDetailsDto> GetReceiptDetailsAsync(string localReceiptId, CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<AdminReceiptDetailsDto>($"/api/admin/receipts/{localReceiptId}", cancellationToken);
    }

    public Task<List<AdminOperationLogDto>> GetOperationsAsync(CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<List<AdminOperationLogDto>>("/api/admin/operations", cancellationToken);
    }

    public Task<AdminSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<AdminSummaryDto>("/api/admin/summary", cancellationToken);
    }
}
