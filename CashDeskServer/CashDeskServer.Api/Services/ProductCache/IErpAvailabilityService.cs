namespace CashDeskServer.Api.Services.ProductCache;

public interface IErpAvailabilityService
{
    Task<bool> IsErpAvailableAsync(CancellationToken cancellationToken);
    Task<string> GetCurrentModeAsync(CancellationToken cancellationToken);
    ErpAvailabilitySnapshot GetSnapshot();
}

public sealed record ErpAvailabilitySnapshot(bool ErpAvailable, DateTime? LastErpCheckAt, string Mode);
