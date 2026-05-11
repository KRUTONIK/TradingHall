using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Api;

public sealed class WorkstationApiClient
{
    private readonly CashDeskApiClient _api;

    internal WorkstationApiClient(CashDeskApiClient api)
    {
        _api = api;
    }

    public Task<EnsureWorkstationResponse> EnsureAsync(CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<EnsureWorkstationResponse>("/api/workstation/ensure", cancellationToken: cancellationToken);
    }
}
