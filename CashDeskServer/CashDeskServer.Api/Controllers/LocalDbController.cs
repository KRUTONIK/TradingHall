using CashDeskServer.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CashDeskServer.Api.Controllers;

[ApiController]
[Route("api/local-db")]
public sealed class LocalDbController : ControllerBase
{
    private readonly CashDeskLocalDbContext _db;

    public LocalDbController(CashDeskLocalDbContext db)
    {
        _db = db;
    }

    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken cancellationToken)
    {
        var sqlitePath = _db.Database.GetDbConnection().DataSource;
        var shiftsCount = await _db.CashShifts.CountAsync(cancellationToken);
        var receiptsCount = await _db.LocalReceipts.CountAsync(cancellationToken);
        var pendingSyncCount = await _db.SyncQueue.CountAsync(x => x.Status == "Pending", cancellationToken);
        var failedSyncCount = await _db.SyncQueue.CountAsync(x => x.Status == "Failed", cancellationToken);

        return Ok(new
        {
            sqlitePath,
            shiftsCount,
            receiptsCount,
            pendingSyncCount,
            failedSyncCount
        });
    }
}
