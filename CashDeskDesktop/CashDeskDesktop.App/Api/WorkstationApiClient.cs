using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Api;

public sealed class WorkstationApiClient
{
    private readonly CashDeskApiClient _api;

    internal WorkstationApiClient(CashDeskApiClient api)
    {
        _api = api;
    }

    public Task<EnsureWorkstationResponse> EnsureAsync(
        string workstationCode,
        string? machineName = null,
        CancellationToken cancellationToken = default)
    {
        var request = new EnsureWorkstationRequest
        {
            WorkstationCode = workstationCode,
            MachineName = string.IsNullOrWhiteSpace(machineName) ? Environment.MachineName : machineName
        };

        return _api.PostAsync<EnsureWorkstationResponse>("/api/workstation/ensure", request, cancellationToken);
    }
}
