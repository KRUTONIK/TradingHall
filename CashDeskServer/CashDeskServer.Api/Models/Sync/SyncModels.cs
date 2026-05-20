namespace CashDeskServer.Api.Models.Sync;

public sealed record SyncProcessResult(
    int ProcessedCount,
    int CompletedCount,
    int FailedCount,
    int StillPendingCount,
    IReadOnlyCollection<SyncProcessError>? Errors = null)
{
    public int SuccessCount => CompletedCount;
}

public sealed record SyncProcessError(
    int SyncItemId,
    string LocalReceiptId,
    string? LastError);

public sealed record SyncStatusResponse(
    int PendingCount,
    int FailedCount,
    int CompletedCount,
    DateTime? LastSyncAt,
    bool HasProblems);

public sealed class SyncOptions
{
    public bool Enabled { get; set; } = true;
    public int IntervalSeconds { get; set; } = 30;
    public int MaxTryCount { get; set; } = 3;
}
