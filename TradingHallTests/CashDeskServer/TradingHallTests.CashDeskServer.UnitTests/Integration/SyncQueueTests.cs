using System.Net;
using System.Net.Http.Json;
using CashDeskServer.Api.Models.Cash;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Integration;

public sealed class SyncQueueTests
{
    [Fact]
    public async Task ConfirmPaid_WhenErpUnavailable_ShouldSaveReceiptAndCreatePendingSyncItem()
    {
        using var factory = new CashDeskTestFactory(erpUnavailableOnConfirm: true);
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        var calculation = await CashDeskTestHelper.CalculateReceiptAsync(client);
        await CashDeskTestHelper.PayReceiptAsync(client, calculation.Receipt.LocalReceiptId);

        var response = await client.PostAsJsonAsync(
            "/api/cash/confirm-paid",
            TestDataFactory.CreateConfirmPaidRequest(calculation.Receipt.LocalReceiptId));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(
            "Не удалось отправить подтверждение оплаты в ERP. Чек сохранён локально и будет отправлен позже.",
            await AssertHelper.ReadMessageAsync(response));

        var receiptResponse = await client.GetAsync($"/api/cash/receipts/{calculation.Receipt.LocalReceiptId}");
        Assert.Equal(HttpStatusCode.OK, receiptResponse.StatusCode);
        var receipt = await AssertHelper.ReadJsonAsync<LocalReceipt>(receiptResponse);
        Assert.Equal("Paid", receipt.Status);
        Assert.Equal("Pending", receipt.SyncStatus);

        var statusResponse = await client.GetAsync("/api/local-db/status");
        Assert.Equal(HttpStatusCode.OK, statusResponse.StatusCode);
        var status = await AssertHelper.ReadJsonAsync<LocalDbStatus>(statusResponse);
        Assert.Equal(1, status.PendingSyncCount);
        Assert.True(status.ReceiptsCount > 0);
    }

    [Fact]
    public async Task SyncQueue_WhenRetryFails_ShouldIncreaseTryCount()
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
    }

    [Fact]
    public async Task SyncQueue_WhenRetrySucceeds_ShouldMarkItemCompleted()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        await storage.AddSyncQueueItemAsync("local-1", "ConfirmReceipt", "{}", null, CancellationToken.None);
        var item = (await storage.GetPendingSyncItemsAsync(CancellationToken.None)).Single();

        await storage.MarkSyncQueueItemCompletedAsync(item.Id, CancellationToken.None);

        Assert.Empty(await storage.GetPendingSyncItemsAsync(CancellationToken.None));
        Assert.Equal("Completed", db.SyncQueue.Single(x => x.Id == item.Id).Status);
    }

    private sealed record LocalDbStatus(
        string SqlitePath,
        int ShiftsCount,
        int ReceiptsCount,
        int PendingSyncCount,
        int FailedSyncCount);
}
