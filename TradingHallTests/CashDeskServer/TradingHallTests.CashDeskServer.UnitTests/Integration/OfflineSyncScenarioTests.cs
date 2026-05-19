using System.Net;
using System.Net.Http.Json;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Sync;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Integration;

public sealed class OfflineSyncScenarioTests
{
    [Fact]
    public async Task ConfirmPaid_WhenErpUnavailable_ShouldKeepReceiptAndCreatePendingQueueItem()
    {
        using var factory = new CashDeskTestFactory(erpUnavailableOnConfirm: true);
        using var client = factory.CreateClient();

        var calculation = await CreatePaidDraftReceiptAsync(client);

        var response = await client.PostAsJsonAsync(
            "/api/cash/confirm-paid",
            TestDataFactory.CreateConfirmPaidRequest(calculation.Receipt.LocalReceiptId));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var message = await AssertHelper.ReadMessageAsync(response);
        Assert.Contains("ERP", message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            "Не удалось отправить подтверждение оплаты в ERP. Чек сохранён локально и будет отправлен позже.",
            await AssertHelper.ReadMessageAsync(response));

        var receiptResponse = await client.GetAsync($"/api/cash/receipts/{calculation.Receipt.LocalReceiptId}");
        var receipt = await AssertHelper.ReadJsonAsync<LocalReceipt>(receiptResponse);
        Assert.Equal("Paid", receipt.Status);
        Assert.Equal("Pending", receipt.SyncStatus);

        var queueResponse = await client.GetAsync("/api/sync/queue");
        var queue = await AssertHelper.ReadJsonAsync<List<SyncQueueItemDto>>(queueResponse);
        Assert.Single(queue);
        Assert.Equal("Pending", queue[0].Status);
        Assert.Equal("ConfirmReceipt", queue[0].OperationType);
    }

    [Fact]
    public async Task Process_WhenErpAvailableAgain_ShouldCompleteQueueAndConfirmReceipt()
    {
        using var factory = new CashDeskTestFactory(erpUnavailableOnConfirm: true);
        using var client = factory.CreateClient();

        var calculation = await CreatePaidDraftReceiptAsync(client);
        await client.PostAsJsonAsync(
            "/api/cash/confirm-paid",
            TestDataFactory.CreateConfirmPaidRequest(calculation.Receipt.LocalReceiptId));

        factory.ErpUnavailableOnConfirm = false;

        var processResponse = await client.PostAsync("/api/sync/process", content: null);

        Assert.Equal(HttpStatusCode.OK, processResponse.StatusCode);
        var processResult = await AssertHelper.ReadJsonAsync<SyncProcessResult>(processResponse);
        Assert.Equal(1, processResult.ProcessedCount);
        Assert.Equal(1, processResult.CompletedCount);

        var queueResponse = await client.GetAsync("/api/sync/queue");
        var queue = await AssertHelper.ReadJsonAsync<List<SyncQueueItemDto>>(queueResponse);
        Assert.Single(queue);
        Assert.Equal("Completed", queue[0].Status);
        Assert.NotNull(queue[0].CompletedAt);

        var receiptResponse = await client.GetAsync($"/api/cash/receipts/{calculation.Receipt.LocalReceiptId}");
        var receipt = await AssertHelper.ReadJsonAsync<LocalReceipt>(receiptResponse);
        Assert.Equal("Confirmed", receipt.Status);
        Assert.Equal("Synced", receipt.SyncStatus);
        Assert.NotNull(receipt.SyncedAt);
    }

    [Fact]
    public async Task CloseShift_WhenReceiptSyncPending_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory(erpUnavailableOnConfirm: true);
        using var client = factory.CreateClient();

        var calculation = await CreatePaidDraftReceiptAsync(client);
        await client.PostAsJsonAsync(
            "/api/cash/confirm-paid",
            TestDataFactory.CreateConfirmPaidRequest(calculation.Receipt.LocalReceiptId));

        var closeResponse = await client.PostAsync("/api/shifts/close", content: null);

        Assert.Equal(HttpStatusCode.BadRequest, closeResponse.StatusCode);
        Assert.Equal(
            "Нельзя закрыть смену, пока есть незавершённые или несинхронизированные чеки",
            await AssertHelper.ReadErrorAsync(closeResponse));
    }

    private static async Task<CalculateReceiptResponse> CreatePaidDraftReceiptAsync(HttpClient client)
    {
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        var draft = await CashDeskTestHelper.CreateDraftAsync(client);
        await CashDeskTestHelper.AddItemAsync(client, draft.LocalReceiptId, productId: 1, quantity: 2m);
        var calculation = await CashDeskTestHelper.CalculateDraftAsync(client, draft.LocalReceiptId);
        await CashDeskTestHelper.PayAsync(client, draft.LocalReceiptId, amount: calculation.Receipt.FinalAmount);
        return calculation;
    }
}
