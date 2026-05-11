using CashDeskServer.Api.Models.Sync;

namespace CashDeskServer.Api.Services.Sync;

public interface ISyncQueueProcessor
{
    Task<SyncProcessResult> ProcessPendingAsync(CancellationToken cancellationToken);
    Task<SyncProcessResult> ProcessOneAsync(int syncQueueItemId, CancellationToken cancellationToken);
}
