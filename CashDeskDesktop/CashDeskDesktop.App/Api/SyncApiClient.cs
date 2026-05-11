using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Api;

public sealed class SyncApiClient
{
    private readonly CashDeskApiClient _api;

    internal SyncApiClient(CashDeskApiClient api)
    {
        _api = api;
    }

    public Task<SyncStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<SyncStatusDto>("/api/sync/status", cancellationToken);
    }

    public Task<List<SyncQueueItemDto>> GetQueueAsync(CancellationToken cancellationToken = default)
    {
        return _api.GetAsync<List<SyncQueueItemDto>>("/api/sync/queue", cancellationToken);
    }

    public Task<SyncProcessResponse> ProcessAsync(CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<SyncProcessResponse>("/api/sync/process", cancellationToken: cancellationToken);
    }

    public Task<SyncProcessResponse> RetryAsync(int id, CancellationToken cancellationToken = default)
    {
        return _api.PostAsync<SyncProcessResponse>($"/api/sync/queue/{id}/retry", cancellationToken: cancellationToken);
    }
}
