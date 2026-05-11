using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using Microsoft.EntityFrameworkCore;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Unit;

public sealed class LocalStorageTests
{
    [Fact]
    public async Task LocalStorage_WhenShiftSaved_ShouldStoreItInSqlite()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);

        await storage.OpenShiftAsync(
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);

        Assert.Equal(1, await db.CashShifts.CountAsync());
    }

    [Fact]
    public async Task LocalStorage_WhenReceiptSaved_ShouldStoreReceiptAndItems()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);

        var receipt = await CreateReadyReceiptAsync(storage);

        Assert.Equal(1, await db.LocalReceipts.CountAsync());
        Assert.Equal(1, await db.LocalReceiptItems.CountAsync());
        Assert.Equal("ReadyForPayment", receipt.Status);
        Assert.Equal("NotFiscalized", receipt.FiscalStatus);
    }

    [Fact]
    public async Task LocalStorage_WhenPaymentUpdated_ShouldStorePaymentData()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);

        await storage.UpdateReceiptPaymentAsync(receipt.LocalReceiptId, "Card", 100m, CancellationToken.None);
        var saved = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);

        Assert.NotNull(saved);
        Assert.Equal("Paid", saved!.Status);
        Assert.Equal("Card", saved.PaymentType);
        Assert.Equal(100m, saved.PaidAmount);
    }

    [Fact]
    public async Task LocalStorage_WhenFiscalInfoUpdated_ShouldStoreFiscalData()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateConfirmedReceiptAsync(storage);

        await storage.UpdateFiscalInfoAsync(
            receipt.LocalReceiptId,
            TestDataFactory.CreateFiscalizationResult(),
            CancellationToken.None);
        var saved = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);

        Assert.NotNull(saved);
        Assert.Equal("Fiscalized", saved!.Status);
        Assert.Equal("Fiscalized", saved.FiscalStatus);
        Assert.Equal("FN-123456", saved.FiscalNumber);
        Assert.Equal("FD-123456", saved.FiscalDocumentNumber);
        Assert.Equal("FP-123456", saved.FiscalSign);
        Assert.NotNull(saved.FiscalizedAt);
    }

    [Fact]
    public async Task LocalStorage_WhenDbContextRecreated_ShouldKeepShiftAndReceipt()
    {
        using var scope = new LocalDbTestScope();
        string localReceiptId;

        await using (var db = scope.CreateDbContext())
        {
            var storage = scope.CreateStorage(db);
            var receipt = await CreateReadyReceiptAsync(storage);
            localReceiptId = receipt.LocalReceiptId;
        }

        await using (var db = scope.CreateDbContext())
        {
            var storage = scope.CreateStorage(db);
            var shift = await storage.GetCurrentShiftAsync(TestDataFactory.WorkstationCode, CancellationToken.None);
            var receipt = await storage.GetReceiptAsync(localReceiptId, null, CancellationToken.None);

            Assert.NotNull(shift);
            Assert.NotNull(receipt);
            Assert.Equal(localReceiptId, receipt!.LocalReceiptId);
        }
    }

    [Fact]
    public async Task SyncQueue_WhenPendingItemAdded_ShouldSaveIt()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);

        await storage.AddSyncQueueItemAsync(
            "local-1",
            "ConfirmReceipt",
            "{\"receiptId\":1001}",
            "ERP недоступна",
            CancellationToken.None);
        var items = await storage.GetPendingSyncItemsAsync(CancellationToken.None);

        Assert.Single(items);
        Assert.Equal("Pending", items.First().Status);
        Assert.Equal("ERP недоступна", items.First().LastError);
    }

    [Fact]
    public async Task SyncQueue_WhenMarkedFailed_ShouldIncreaseTryCountAndSaveError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        await storage.AddSyncQueueItemAsync("local-1", "ConfirmReceipt", "{}", null, CancellationToken.None);
        var item = (await storage.GetPendingSyncItemsAsync(CancellationToken.None)).Single();

        await storage.MarkSyncQueueItemFailedAsync(
            item.Id,
            "Не получилось отправить чек в ERP",
            CancellationToken.None);
        var failed = (await storage.GetPendingSyncItemsAsync(CancellationToken.None)).Single();

        Assert.Equal("Failed", failed.Status);
        Assert.Equal(1, failed.TryCount);
        Assert.Equal("Не получилось отправить чек в ERP", failed.LastError);
        Assert.NotNull(failed.LastTryAt);
    }

    [Fact]
    public async Task SyncQueue_WhenMarkedCompleted_ShouldSetCompletedStatus()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        await storage.AddSyncQueueItemAsync("local-1", "ConfirmReceipt", "{}", null, CancellationToken.None);
        var item = (await storage.GetPendingSyncItemsAsync(CancellationToken.None)).Single();

        await storage.MarkSyncQueueItemCompletedAsync(item.Id, CancellationToken.None);
        var saved = await db.SyncQueue.FirstAsync(x => x.Id == item.Id);

        Assert.Equal("Completed", saved.Status);
        Assert.NotNull(saved.CompletedAt);
    }

    private static async Task<LocalReceipt> CreateReadyReceiptAsync(ILocalCashDeskStorage storage)
    {
        var shift = await storage.OpenShiftAsync(
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);

        return await storage.SaveCalculatedReceiptAsync(
            TestDataFactory.CreateCalculateRequest(),
            TestDataFactory.CreateCalculateResult(),
            shift.ShiftId,
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);
    }

    private static async Task<LocalReceipt> CreateConfirmedReceiptAsync(ILocalCashDeskStorage storage)
    {
        var receipt = await CreateReadyReceiptAsync(storage);
        await storage.UpdateReceiptPaymentAsync(receipt.LocalReceiptId, "Cash", 100m, CancellationToken.None);
        return await storage.MarkReceiptConfirmedAsync(receipt.LocalReceiptId, CancellationToken.None);
    }
}
