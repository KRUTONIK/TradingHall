using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Sync;
using CashDeskServer.Api.Services.Sync;
using CashDeskServer.Api.State;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CashDeskServer.Api.Controllers;

[ApiController]
[Route("api/sync")]
public sealed class SyncController : ControllerBase
{
    private readonly CashDeskSessionState _sessionState;
    private readonly CashDeskLocalDbContext _db;
    private readonly ISyncQueueProcessor _syncQueueProcessor;

    public SyncController(
        CashDeskSessionState sessionState,
        CashDeskLocalDbContext db,
        ISyncQueueProcessor syncQueueProcessor)
    {
        _sessionState = sessionState;
        _db = db;
        _syncQueueProcessor = syncQueueProcessor;
    }

    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken cancellationToken)
    {
        var pendingCount = await _db.SyncQueue.CountAsync(x => x.Status == "Pending" || x.Status == "Processing", cancellationToken);
        var failedCount = await _db.SyncQueue.CountAsync(x => x.Status == "Failed", cancellationToken);
        var completedCount = await _db.SyncQueue.CountAsync(x => x.Status == "Completed", cancellationToken);
        var lastSyncAt = await _db.SyncQueue
            .Where(x => x.CompletedAt != null)
            .OrderByDescending(x => x.CompletedAt)
            .Select(x => x.CompletedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return Ok(new SyncStatusResponse(
            pendingCount,
            failedCount,
            completedCount,
            lastSyncAt,
            pendingCount > 0 || failedCount > 0));
    }

    [HttpGet("queue")]
    public async Task<IActionResult> Queue(CancellationToken cancellationToken)
    {
        var items = await _db.SyncQueue
            .AsNoTracking()
            .OrderBy(x => x.CreatedAt)
            .Select(x => new SyncQueueItemDto(
                x.Id,
                x.LocalReceiptId,
                x.OperationType,
                x.PayloadJson,
                x.Status,
                x.TryCount,
                x.LastError,
                x.CreatedAt,
                x.LastTryAt,
                x.CompletedAt))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [HttpPost("process")]
    public async Task<IActionResult> Process(CancellationToken cancellationToken)
    {
        if (!_sessionState.IsCashierLoggedIn)
        {
            return Unauthorized(new { error = "Сначала войдите под кассиром" });
        }

        try
        {
            return Ok(await _syncQueueProcessor.ProcessPendingAsync(cancellationToken));
        }
        catch
        {
            return BadRequest(new { error = "Не получилось выполнить синхронизацию" });
        }
    }

    [HttpPost("queue/{id:int}/retry")]
    public async Task<IActionResult> Retry([FromRoute] int id, CancellationToken cancellationToken)
    {
        if (!_sessionState.IsCashierLoggedIn)
        {
            return Unauthorized(new { error = "Сначала войдите под кассиром" });
        }

        var item = await _db.SyncQueue.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (item is null)
        {
            return NotFound(new { error = "Запись очереди не найдена" });
        }

        if (item.Status == "Completed")
        {
            return BadRequest(new { error = "Эта запись уже синхронизирована" });
        }

        item.Status = "Pending";
        item.LastError = null;
        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            return Ok(await _syncQueueProcessor.ProcessOneAsync(id, cancellationToken));
        }
        catch
        {
            return BadRequest(new { error = "Не получилось выполнить синхронизацию" });
        }
    }
}
