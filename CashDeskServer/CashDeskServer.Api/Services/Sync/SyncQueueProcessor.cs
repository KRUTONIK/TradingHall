using System.Text.Json;
using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Sync;
using CashDeskServer.Api.Services.Audit;
using CashDeskServer.Api.State;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace CashDeskServer.Api.Services.Sync;

public sealed class SyncQueueProcessor : ISyncQueueProcessor
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly CashDeskLocalDbContext _db;
    private readonly ILocalCashDeskStorage _storage;
    private readonly ErpClient _erpClient;
    private readonly CashDeskSessionState _sessionState;
    private readonly SyncOptions _options;
    private readonly ICashOperationLogger _operationLogger;
    private readonly string _internalSharedKey;

    public SyncQueueProcessor(
        CashDeskLocalDbContext db,
        ILocalCashDeskStorage storage,
        ErpClient erpClient,
        CashDeskSessionState sessionState,
        IOptions<SyncOptions> options,
        ICashOperationLogger? operationLogger = null,
        IConfiguration? configuration = null)
    {
        _db = db;
        _storage = storage;
        _erpClient = erpClient;
        _sessionState = sessionState;
        _options = options.Value;
        _operationLogger = operationLogger ?? NoopCashOperationLogger.Instance;
        _internalSharedKey = configuration?["InternalApi:SharedKey"]
            ?? configuration?["Erp:InternalSharedKey"]
            ?? "internal-shared-key";
    }

    public async Task<SyncProcessResult> ProcessPendingAsync(CancellationToken cancellationToken)
    {
        var ids = await _db.SyncQueue
            .AsNoTracking()
            .Where(x => x.Status == "Pending" || x.Status == "Failed")
            .OrderBy(x => x.CreatedAt)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        var processedCount = 0;
        var completedCount = 0;
        var failedCount = 0;
        var errors = new List<SyncProcessError>();

        foreach (var id in ids)
        {
            var result = await ProcessOneInternalAsync(id, cancellationToken);
            if (result.Processed)
            {
                processedCount++;
            }

            if (result.Completed)
            {
                completedCount++;
            }

            if (result.Failed)
            {
                failedCount++;
                errors.Add(new SyncProcessError(result.SyncItemId, result.LocalReceiptId, result.LastError));
            }
        }

        return new SyncProcessResult(
            processedCount,
            completedCount,
            failedCount,
            await CountStillPendingAsync(cancellationToken),
            errors);
    }

    public async Task<SyncProcessResult> ProcessOneAsync(int syncQueueItemId, CancellationToken cancellationToken)
    {
        var result = await ProcessOneInternalAsync(syncQueueItemId, cancellationToken);

        return new SyncProcessResult(
            result.Processed ? 1 : 0,
            result.Completed ? 1 : 0,
            result.Failed ? 1 : 0,
            await CountStillPendingAsync(cancellationToken),
            result.Failed
                ? new[] { new SyncProcessError(result.SyncItemId, result.LocalReceiptId, result.LastError) }
                : Array.Empty<SyncProcessError>());
    }

    private async Task<ProcessOneResult> ProcessOneInternalAsync(
        int syncQueueItemId,
        CancellationToken cancellationToken)
    {
        var item = await _db.SyncQueue.FirstOrDefaultAsync(x => x.Id == syncQueueItemId, cancellationToken)
            ?? throw new InvalidOperationException("Запись очереди не найдена");

        if (item.Status == "Completed")
        {
            return new ProcessOneResult(item.Id, item.LocalReceiptId, false, true, false, item.LastError);
        }

        item.Status = "Processing";
        item.LastTryAt = DateTime.UtcNow;
        await UpdateReceiptProcessingAsync(item.LocalReceiptId, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            await SendToErpAsync(item, cancellationToken);

            item.Status = "Completed";
            item.LastError = null;
            item.LastTryAt = DateTime.UtcNow;
            item.CompletedAt = DateTime.UtcNow;
            await _storage.MarkSyncQueueItemCompletedAsync(item.Id, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);

            var receipt = await _storage.GetReceiptAsync(item.LocalReceiptId, null, cancellationToken);
            await _operationLogger.LogAsync(
                "SyncCompleted",
                "Синхронизация выполнена",
                receipt?.ShiftId,
                item.LocalReceiptId,
                new { item.Id, item.OperationType },
                cancellationToken);

            return new ProcessOneResult(item.Id, item.LocalReceiptId, true, true, false, null);
        }
        catch (Exception ex) when (ex is ExternalApiException or InvalidOperationException or JsonException)
        {
            var errorMessage = string.IsNullOrWhiteSpace(ex.Message)
                ? "Не получилось выполнить синхронизацию"
                : ex.Message;

            item.TryCount++;
            item.LastTryAt = DateTime.UtcNow;
            item.LastError = errorMessage;
            item.Status = item.TryCount >= _options.MaxTryCount ? "Failed" : "Pending";
            await UpdateReceiptAfterErrorAsync(item.LocalReceiptId, item.Status, item.TryCount, errorMessage, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);

            var receipt = await _storage.GetReceiptAsync(item.LocalReceiptId, null, cancellationToken);
            await _operationLogger.LogAsync(
                "SyncFailed",
                "Ошибка синхронизации",
                receipt?.ShiftId,
                item.LocalReceiptId,
                new { item.Id, item.OperationType, errorMessage, item.TryCount, item.Status },
                cancellationToken);

            return new ProcessOneResult(item.Id, item.LocalReceiptId, true, false, true, errorMessage);
        }
    }

    private async Task SendToErpAsync(
        Infrastructure.Persistence.Entities.SyncQueueItemEntity item,
        CancellationToken cancellationToken)
    {
        if (item.OperationType != "SubmitOfflineReceipt" && string.IsNullOrWhiteSpace(_sessionState.CashierToken))
        {
            throw new InvalidOperationException("Сначала войдите под кассиром");
        }

        if (item.OperationType == "ConfirmReceipt")
        {
            var payload = JsonSerializer.Deserialize<ErpReceiptWorkflowRequest>(item.PayloadJson, JsonOptions)
                ?? throw new InvalidOperationException("Данные синхронизации повреждены");

            var result = await _erpClient.ConfirmAsync(payload, _sessionState.CashierToken!, cancellationToken);
            if (!IsOfflineImportSuccess(result.Status))
            {
                throw new InvalidOperationException("ERP не подтвердила покупку");
            }

            await _storage.MarkReceiptConfirmedAsync(item.LocalReceiptId, cancellationToken);
            return;
        }

        if (item.OperationType == "RollbackReceipt")
        {
            var payload = JsonSerializer.Deserialize<ErpRollbackReceiptRequest>(item.PayloadJson, JsonOptions)
                ?? throw new InvalidOperationException("Данные синхронизации повреждены");

            var result = await _erpClient.RollbackAsync(payload, _sessionState.CashierToken!, cancellationToken);
            if (!string.Equals(result.Status, "RolledBack", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("ERP не выполнила откат");
            }

            await _storage.MarkReceiptRolledBackAsync(item.LocalReceiptId, cancellationToken);
            return;
        }

        if (item.OperationType == "SubmitOfflineReceipt")
        {
            var payload = JsonSerializer.Deserialize<ErpImportOfflineReceiptRequest>(item.PayloadJson, JsonOptions)
                ?? throw new InvalidOperationException("Данные синхронизации повреждены");

            var result = await _erpClient.ImportOfflineReceiptAsync(payload, _internalSharedKey, cancellationToken);
            if (!IsOfflineImportSuccess(result.Status))
            {
                throw new InvalidOperationException("ERP не приняла offline-чек");
            }

            var erpReceiptId = result.ReceiptId > 0 ? result.ReceiptId : result.ErpReceiptId;
            if (erpReceiptId <= 0)
            {
                throw new InvalidOperationException("ERP приняла offline-чек, но не вернула erpReceiptId");
            }

            await _storage.MarkOfflineReceiptImportedAsync(item.LocalReceiptId, erpReceiptId, cancellationToken);
            return;
        }

        throw new InvalidOperationException("Неизвестная операция синхронизации");
    }

    private async Task UpdateReceiptProcessingAsync(string localReceiptId, CancellationToken cancellationToken)
    {
        var receipt = await _db.LocalReceipts.FirstOrDefaultAsync(
            x => x.LocalReceiptId == localReceiptId,
            cancellationToken);

        if (receipt is null)
        {
            return;
        }

        receipt.SyncStatus = "Processing";
        receipt.UpdatedAt = DateTime.UtcNow;
    }

    private async Task UpdateReceiptAfterErrorAsync(
        string localReceiptId,
        string queueStatus,
        int tryCount,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        var receipt = await _db.LocalReceipts.FirstOrDefaultAsync(
            x => x.LocalReceiptId == localReceiptId,
            cancellationToken);

        if (receipt is null)
        {
            return;
        }

        receipt.SyncStatus = queueStatus == "Failed" ? "Failed" : "Pending";
        receipt.SyncTryCount = tryCount;
        receipt.LastSyncError = errorMessage;
        receipt.UpdatedAt = DateTime.UtcNow;
    }

    private Task<int> CountStillPendingAsync(CancellationToken cancellationToken)
    {
        return _db.SyncQueue.CountAsync(
            x => x.Status == "Pending" || x.Status == "Processing",
            cancellationToken);
    }

    private static bool IsOfflineImportSuccess(string? status)
    {
        return string.Equals(status, "Confirmed", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "ImportedOffline", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "Completed", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "Paid", StringComparison.OrdinalIgnoreCase);
    }

    private sealed record ProcessOneResult(
        int SyncItemId,
        string LocalReceiptId,
        bool Processed,
        bool Completed,
        bool Failed,
        string? LastError);
}
