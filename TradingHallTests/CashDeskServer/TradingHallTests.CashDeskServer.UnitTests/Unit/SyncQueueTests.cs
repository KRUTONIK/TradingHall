using System.Net;
using System.Text.Json;
using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Controllers;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Sync;
using CashDeskServer.Api.Services.Sync;
using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Unit;

public sealed class SyncQueueTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task ConfirmPaid_WhenErpUnavailable_ShouldSaveReceiptToSyncQueue()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreatePaidReceiptAsync(storage);
        var controller = CreateCashController(storage, CreateLoggedSession(), CreateErpClient(HttpStatusCode.ServiceUnavailable));

        var result = await controller.ConfirmPaid(
            TestDataFactory.CreateConfirmPaidRequest(receipt.LocalReceiptId),
            CancellationToken.None);

        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
        Assert.Equal(202, objectResult.StatusCode);

        var saved = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);
        var queueItem = db.SyncQueue.Single();
        Assert.NotNull(saved);
        Assert.Equal("SyncPending", saved!.Status);
        Assert.Equal("Pending", saved.SyncStatus);
        Assert.Equal("ConfirmReceipt", queueItem.OperationType);
        Assert.Equal("Pending", queueItem.Status);
    }

    [Fact]
    public async Task ProcessPending_WhenErpAvailable_ShouldMarkQueueItemCompleted()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateQueuedReceiptAsync(storage);
        var processor = CreateProcessor(db, storage, CreateErpClient(HttpStatusCode.OK), CreateLoggedSession());

        var result = await processor.ProcessPendingAsync(CancellationToken.None);

        var saved = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);
        var queueItem = db.SyncQueue.Single();
        Assert.Equal(1, result.ProcessedCount);
        Assert.Equal(1, result.CompletedCount);
        Assert.Equal("Completed", queueItem.Status);
        Assert.NotNull(queueItem.CompletedAt);
        Assert.Equal("Confirmed", saved!.Status);
        Assert.Equal("Synced", saved.SyncStatus);
    }

    [Fact]
    public async Task ProcessPending_WhenErpUnavailable_ShouldIncreaseTryCount()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateQueuedReceiptAsync(storage);
        var processor = CreateProcessor(db, storage, CreateErpClient(HttpStatusCode.ServiceUnavailable), CreateLoggedSession());

        var result = await processor.ProcessPendingAsync(CancellationToken.None);

        var saved = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);
        var queueItem = db.SyncQueue.Single();
        Assert.Equal(1, result.ProcessedCount);
        Assert.Equal(1, result.FailedCount);
        Assert.Equal("Pending", queueItem.Status);
        Assert.Equal(1, queueItem.TryCount);
        Assert.Equal("SyncPending", saved!.Status);
        Assert.Equal("Pending", saved.SyncStatus);
        Assert.False(string.IsNullOrWhiteSpace(saved.LastSyncError));
    }

    [Fact]
    public async Task ProcessPending_WhenMaxTryCountReached_ShouldMarkItemFailed()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateQueuedReceiptAsync(storage);
        var processor = CreateProcessor(
            db,
            storage,
            CreateErpClient(HttpStatusCode.ServiceUnavailable),
            CreateLoggedSession(),
            maxTryCount: 1);

        await processor.ProcessPendingAsync(CancellationToken.None);

        var saved = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);
        var queueItem = db.SyncQueue.Single();
        Assert.Equal("Failed", queueItem.Status);
        Assert.Equal(1, queueItem.TryCount);
        Assert.Equal("SyncFailed", saved!.Status);
        Assert.Equal("Failed", saved.SyncStatus);
    }

    [Fact]
    public async Task Retry_WhenQueueItemFailed_ShouldSetStatusPending()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        await CreateQueuedReceiptAsync(storage);
        var queueItem = db.SyncQueue.Single();
        queueItem.Status = "Failed";
        queueItem.TryCount = 1;
        queueItem.LastError = "ERP недоступна";
        await db.SaveChangesAsync();
        var controller = CreateSyncController(
            db,
            CreateProcessor(db, storage, CreateErpClient(HttpStatusCode.ServiceUnavailable), CreateLoggedSession()),
            CreateLoggedSession());

        var result = await controller.Retry(queueItem.Id, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("Pending", db.SyncQueue.Single().Status);
        Assert.Null(db.SyncQueue.Single().CompletedAt);
    }

    [Fact]
    public async Task Retry_WhenQueueItemCompleted_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        await CreateQueuedReceiptAsync(storage);
        var queueItem = db.SyncQueue.Single();
        queueItem.Status = "Completed";
        await db.SaveChangesAsync();
        var controller = CreateSyncController(
            db,
            CreateProcessor(db, storage, CreateErpClient(HttpStatusCode.OK), CreateLoggedSession()),
            CreateLoggedSession());

        var result = await controller.Retry(queueItem.Id, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Эта запись уже синхронизирована", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task SyncStatus_WhenQueueHasPendingItems_ShouldShowProblems()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        await CreateQueuedReceiptAsync(storage);
        var controller = CreateSyncController(
            db,
            CreateProcessor(db, storage, CreateErpClient(HttpStatusCode.OK), CreateLoggedSession()),
            CreateLoggedSession());

        var result = await controller.Status(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var status = Assert.IsType<SyncStatusResponse>(ok.Value);
        Assert.True(status.HasProblems);
        Assert.Equal(1, status.PendingCount);
    }

    [Fact]
    public async Task CloseShift_WhenReceiptSyncPending_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        await CreateQueuedReceiptAsync(storage);
        var controller = new ShiftController(CreateLoggedSession(), storage, CreateProvider());

        var result = await controller.Close(CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(
            "Нельзя закрыть смену, пока есть незавершённые или несинхронизированные чеки",
            AssertHelper.GetError(result));
    }

    private static async Task<LocalReceipt> CreatePaidReceiptAsync(ILocalCashDeskStorage storage)
    {
        var shift = await storage.OpenShiftAsync(
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);

        var receipt = await storage.SaveCalculatedReceiptAsync(
            TestDataFactory.CreateCalculateRequest(),
            TestDataFactory.CreateCalculateResult(),
            shift.ShiftId,
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);

        return await storage.UpdateReceiptPaymentAsync(receipt.LocalReceiptId, "Cash", 100m, CancellationToken.None);
    }

    private static async Task<LocalReceipt> CreateQueuedReceiptAsync(ILocalCashDeskStorage storage)
    {
        var receipt = await CreatePaidReceiptAsync(storage);
        await storage.MarkReceiptSyncPendingAsync(receipt.LocalReceiptId, CancellationToken.None);
        await storage.AddSyncQueueItemAsync(
            receipt.LocalReceiptId,
            "ConfirmReceipt",
            JsonSerializer.Serialize(
                new ErpReceiptWorkflowRequest(receipt.ErpReceiptId, TestDataFactory.WorkstationCode),
                JsonOptions),
            "ERP недоступна",
            CancellationToken.None);

        return (await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None))!;
    }

    private static SyncQueueProcessor CreateProcessor(
        CashDeskLocalDbContext db,
        ILocalCashDeskStorage storage,
        ErpClient erpClient,
        CashDeskSessionState session,
        int maxTryCount = 3)
    {
        return new SyncQueueProcessor(
            db,
            storage,
            erpClient,
            session,
            Options.Create(new SyncOptions { MaxTryCount = maxTryCount }));
    }

    private static SyncController CreateSyncController(
        CashDeskLocalDbContext db,
        ISyncQueueProcessor processor,
        CashDeskSessionState session)
    {
        return new SyncController(session, db, processor);
    }

    private static CashController CreateCashController(
        ILocalCashDeskStorage storage,
        CashDeskSessionState session,
        ErpClient erpClient)
    {
        return new CashController(erpClient, session, storage, CreateProvider());
    }

    private static ErpClient CreateErpClient(HttpStatusCode confirmStatus)
    {
        return new ErpClient(new HttpClient(new StubHttpMessageHandler((request, _) =>
        {
            if (request.RequestUri?.AbsolutePath == "/api/sales/confirm")
            {
                return Task.FromResult(StubHttpMessageHandler.Json(
                    confirmStatus,
                    confirmStatus == HttpStatusCode.OK
                        ? "{\"receiptId\":1001,\"status\":\"Confirmed\",\"message\":\"Покупка подтверждена\"}"
                        : "{\"error\":\"ERP недоступна\"}"));
            }

            return Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.NotFound, "{\"error\":\"Метод не найден\"}"));
        }))
        {
            BaseAddress = new Uri("http://localhost:8081")
        });
    }

    private static CashDeskSessionState CreateLoggedSession()
    {
        var session = new CashDeskSessionState();
        session.SetCashier("token-test", TestDataFactory.CashierLogin, TestDataFactory.CashierName);
        session.SetWorkstation(TestDataFactory.WorkstationCode);
        return session;
    }

    private static WorkstationCodeProvider CreateProvider()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["WORKSTATION_CODE"] = TestDataFactory.WorkstationCode
            })
            .Build();

        return new WorkstationCodeProvider(config);
    }
}
