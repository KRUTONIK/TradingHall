using CashDeskServer.Api.Clients;
using Microsoft.Extensions.Options;

namespace CashDeskServer.Api.Services.ProductCache;

public sealed class ErpAvailabilityService : IErpAvailabilityService
{
    private readonly ErpClient _erpClient;
    private readonly IOptionsMonitor<ProductCacheOptions> _options;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private DateTime? _lastErpCheckAt;
    private bool _lastErpAvailable = true;

    public ErpAvailabilityService(
        ErpClient erpClient,
        IOptionsMonitor<ProductCacheOptions> options)
    {
        _erpClient = erpClient;
        _options = options;
    }

    public async Task<bool> IsErpAvailableAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _options.CurrentValue.ErpTimeoutSeconds)));

            _lastErpAvailable = await _erpClient.PingAsync(timeoutCts.Token);
            _lastErpCheckAt = DateTime.UtcNow;
            return _lastErpAvailable;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> GetCurrentModeAsync(CancellationToken cancellationToken)
    {
        var available = await IsErpAvailableAsync(cancellationToken);
        return available ? "Online" : "Offline";
    }

    public ErpAvailabilitySnapshot GetSnapshot()
    {
        return new ErpAvailabilitySnapshot(
            _lastErpAvailable,
            _lastErpCheckAt,
            _lastErpAvailable ? "Online" : "Offline");
    }
}
