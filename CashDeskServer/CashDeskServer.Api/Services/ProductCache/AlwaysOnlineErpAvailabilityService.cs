namespace CashDeskServer.Api.Services.ProductCache;

public sealed class AlwaysOnlineErpAvailabilityService : IErpAvailabilityService
{
    public Task<bool> IsErpAvailableAsync(CancellationToken cancellationToken)
        => Task.FromResult(true);

    public Task<string> GetCurrentModeAsync(CancellationToken cancellationToken)
        => Task.FromResult("Online");

    public ErpAvailabilitySnapshot GetSnapshot()
        => new(true, null, "Online");
}
