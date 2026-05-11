using CashDeskServer.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Helpers;

internal sealed class LocalDbTestScope : IDisposable
{
    private readonly string _directoryPath;

    public LocalDbTestScope()
    {
        _directoryPath = Path.Combine(Path.GetTempPath(), "cashdesk-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directoryPath);

        DbPath = Path.Combine(_directoryPath, "cashdesk-local.db");
        Options = new DbContextOptionsBuilder<CashDeskLocalDbContext>()
            .UseSqlite($"Data Source={DbPath}")
            .Options;
    }

    public string DbPath { get; }

    public DbContextOptions<CashDeskLocalDbContext> Options { get; }

    public CashDeskLocalDbContext CreateDbContext()
    {
        var db = new CashDeskLocalDbContext(Options);
        db.Database.EnsureCreated();
        return db;
    }

    public EfLocalCashDeskStorage CreateStorage(CashDeskLocalDbContext db)
    {
        return new EfLocalCashDeskStorage(db);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directoryPath))
            {
                Directory.Delete(_directoryPath, recursive: true);
            }
        }
        catch
        {
            // В тестах удаление временной папки не должно маскировать реальную ошибку проверки.
        }
    }
}
