using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Api;

public sealed class ShiftApiClient
{
    private readonly CashDeskApiClient _api;

    internal ShiftApiClient(CashDeskApiClient api)
    {
        _api = api;
    }

    public Task<ShiftDto> OpenAsync(CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<ShiftDto>("/api/shifts/open", cancellationToken: cancellationToken);
    }

    public Task<ShiftDto> CurrentAsync(CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<ShiftDto>("/api/shifts/current", cancellationToken);
    }

    public Task<CloseShiftResponse> CloseAsync(CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<CloseShiftResponse>("/api/shifts/close", cancellationToken: cancellationToken);
    }
}
