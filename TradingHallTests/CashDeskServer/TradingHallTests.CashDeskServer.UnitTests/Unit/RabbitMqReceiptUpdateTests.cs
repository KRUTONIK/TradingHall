using System.Net;
using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Controllers;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Messaging;
using CashDeskServer.Api.Services.Audit;
using CashDeskServer.Api.Services.Messaging;
using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Unit;

public sealed class RabbitMqReceiptUpdateTests
{
    [Fact]
    public void CashDesk_ShouldNotHaveDirectLoyaltyClient()
    {
        var assembly = typeof(Program).Assembly;

        Assert.Null(assembly.GetType("CashDeskServer.Api.Clients.LoyaltyClient"));
        Assert.DoesNotContain(
            typeof(AuthController).GetConstructors().SelectMany(x => x.GetParameters()),
            parameter => parameter.ParameterType.Name.Contains("Loyalty", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SendToErp_WhenReceiptDraft_ShouldSendOnlyErpRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        var capturedPaths = new List<string>();
        var controller = CreateController(storage, CreateLoggedSession(), (request, _) =>
        {
            capturedPaths.Add(request.RequestUri?.AbsolutePath ?? string.Empty);
            return JsonAsync(HttpStatusCode.OK, new
            {
                receiptId = 1001,
                status = "WaitingForLoyalty",
                finalAmount = 100m,
                spentBonuses = 0m,
                earnedBonuses = 5m,
                discountAmount = 0m,
                terminalInfo = (object?)null,
                couponPrint = (object?)null,
                appliedOfferIds = Array.Empty<int>()
            });
        });

        var result = await controller.SendDraftToErp(receipt.LocalReceiptId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<SendReceiptToErpResponse>(ok.Value);
        Assert.Equal("WaitingForLoyalty", response.Receipt.Status);
        Assert.Contains("/api/sales/cashdesk/submit", capturedPaths);
        Assert.DoesNotContain(capturedPaths, path => path.Contains("loyalty", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SendToErp_WhenReceiptDraft_ShouldNotSendCustomerPhone()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        string? capturedBody = null;
        var controller = CreateController(storage, CreateLoggedSession(), async (request, _) =>
        {
            capturedBody = request.Content is null ? null : await request.Content.ReadAsStringAsync();
            return await JsonAsync(HttpStatusCode.OK, new
            {
                receiptId = 1001,
                status = "WaitingForLoyalty",
                finalAmount = 100m,
                spentBonuses = 0m,
                earnedBonuses = 0m,
                discountAmount = 0m,
                terminalInfo = (object?)null,
                couponPrint = (object?)null,
                appliedOfferIds = Array.Empty<int>()
            });
        });

        var result = await controller.SendDraftToErp(receipt.LocalReceiptId, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(capturedBody);
        Assert.DoesNotContain("customerPhone", capturedBody!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("requestedBonuses", capturedBody!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ProcessReceiptUpdatedEvent_WhenStatusWaitingForLoyalty_ShouldKeepReceiptWaiting()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        var waiting = await storage.MarkReceiptWaitingForLoyaltyAsync(
            receipt.LocalReceiptId,
            "corr-waiting",
            CancellationToken.None,
            erpReceiptId: 1001);
        var processor = CreateProcessor(storage);

        var result = await processor.ProcessAsync(
            CreateReceiptUpdatedEvent("msg-waiting", waiting.CorrelationId!, status: "WaitingForLoyalty"),
            CancellationToken.None);
        var updated = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);

        Assert.True(result.IsProcessed);
        Assert.Equal("WaitingForLoyalty", updated!.Status);
        Assert.Equal(100m, updated.InitialAmount);
        Assert.Equal(100m, updated.FinalAmount);
    }

    [Fact]
    public async Task ProcessReceiptUpdatedEvent_WhenCorrelationMatches_ShouldMakeReceiptReadyForPayment()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        var waiting = await storage.MarkReceiptWaitingForLoyaltyAsync(
            receipt.LocalReceiptId,
            "corr-1",
            CancellationToken.None);
        var processor = CreateProcessor(storage);

        var result = await processor.ProcessAsync(CreateReceiptUpdatedEvent("msg-1", waiting.CorrelationId!), CancellationToken.None);
        var updated = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);

        Assert.True(result.IsProcessed);
        Assert.Equal(receipt.LocalReceiptId, result.LocalReceiptId);
        Assert.NotNull(updated);
        Assert.Equal("ReadyForPayment", updated!.Status);
        Assert.Equal(1001, updated.ErpReceiptId);
        Assert.Equal("msg-1", updated.LastReceiptEventMessageId);
    }

    [Fact]
    public async Task ProcessReceiptUpdatedEvent_WhenDesktopReturnsCalculatedErpReceiptId_ShouldReplaceErpReceiptId()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        var waiting = await storage.MarkReceiptWaitingForLoyaltyAsync(
            receipt.LocalReceiptId,
            "corr-calculated-id",
            CancellationToken.None,
            erpReceiptId: 36);
        var processor = CreateProcessor(storage);

        var result = await processor.ProcessAsync(
            CreateReceiptUpdatedEvent(
                "msg-calculated-id",
                waiting.CorrelationId!,
                finalAmount: 80m,
                status: "Calculated",
                receiptId: 55),
            CancellationToken.None);
        var updated = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);

        Assert.True(result.IsProcessed);
        Assert.Equal("ReadyForPayment", updated!.Status);
        Assert.Equal(55, updated.ErpReceiptId);
        Assert.Equal(80m, updated.FinalAmount);
    }

    [Fact]
    public async Task ProcessReceiptUpdatedEvent_WhenCorrelationMissingButErpReceiptIdMatches_ShouldMakeReceiptReadyForPayment()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        await storage.MarkReceiptWaitingForLoyaltyAsync(
            receipt.LocalReceiptId,
            "corr-original",
            CancellationToken.None,
            erpReceiptId: 1001);
        var processor = CreateProcessor(storage);

        var result = await processor.ProcessAsync(
            CreateReceiptUpdatedEvent("msg-no-corr", string.Empty, finalAmount: 80m, status: "ReadyForPayment"),
            CancellationToken.None);
        var updated = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);

        Assert.True(result.IsProcessed);
        Assert.Equal(receipt.LocalReceiptId, result.LocalReceiptId);
        Assert.NotNull(updated);
        Assert.Equal("ReadyForPayment", updated!.Status);
        Assert.Equal(80m, updated.FinalAmount);
        Assert.Equal("msg-no-corr", updated.LastReceiptEventMessageId);
    }

    [Fact]
    public async Task ProcessReceiptUpdatedEvent_WhenMessageAlreadyProcessed_ShouldNotChangeReceiptAgain()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        await storage.MarkReceiptWaitingForLoyaltyAsync(receipt.LocalReceiptId, "corr-2", CancellationToken.None);
        var processor = CreateProcessor(storage);

        var first = await processor.ProcessAsync(CreateReceiptUpdatedEvent("msg-2", "corr-2", finalAmount: 90m), CancellationToken.None);
        var second = await processor.ProcessAsync(CreateReceiptUpdatedEvent("msg-2", "corr-2", finalAmount: 10m), CancellationToken.None);
        var updated = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);

        Assert.True(first.IsProcessed);
        Assert.True(second.IsDuplicate);
        Assert.Equal(90m, updated!.FinalAmount);
    }

    [Fact]
    public async Task ProcessReceiptUpdatedEvent_WhenReceiptNotFound_ShouldSkipMessageWithoutRetryLoop()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var processor = CreateProcessor(storage);

        var result = await processor.ProcessAsync(CreateReceiptUpdatedEvent("msg-missing", "unknown-corr"), CancellationToken.None);
        var retry = await processor.ProcessAsync(CreateReceiptUpdatedEvent("msg-missing", "unknown-corr"), CancellationToken.None);

        Assert.False(result.IsProcessed);
        Assert.True(result.IsDuplicate);
        Assert.True(retry.IsDuplicate);
        Assert.False(result.ShouldRetry);
    }

    [Fact]
    public async Task ProcessReceiptUpdatedEvent_WhenLoyaltyRequiresPhone_ShouldReturnIntegrationErrorForCashier()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        var waiting = await storage.MarkReceiptWaitingForLoyaltyAsync(
            receipt.LocalReceiptId,
            "corr-phone-error",
            CancellationToken.None);
        var processor = CreateProcessor(storage);

        await processor.ProcessAsync(
            CreateReceiptUpdatedEvent(
                "msg-phone-error",
                waiting.CorrelationId!,
                status: "Failed",
                errorMessage: "Телефон клиента обязателен для расчёта лояльности."),
            CancellationToken.None);
        var updated = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);

        Assert.Equal("Failed", updated!.Status);
        Assert.Equal(
            "Лояльность не смогла обработать чек. Проверьте модуль лояльности или настройки ERP.",
            updated.LastSyncError);
    }

    [Fact]
    public async Task Pay_WhenReceiptWaitingForLoyalty_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        await storage.MarkReceiptWaitingForLoyaltyAsync(receipt.LocalReceiptId, "corr-3", CancellationToken.None);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, amount: 100m),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Чек ещё не готов к оплате", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task ProcessReceiptUpdatedEvent_WhenReceiptPaidAndFailedEventArrives_ShouldKeepPaidStatus()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        var waiting = await storage.MarkReceiptWaitingForLoyaltyAsync(
            receipt.LocalReceiptId,
            "corr-old-failed",
            CancellationToken.None,
            erpReceiptId: 1001);
        var processor = CreateProcessor(storage);
        await processor.ProcessAsync(
            CreateReceiptUpdatedEvent("msg-ready-before-failed", waiting.CorrelationId!, finalAmount: 100m),
            CancellationToken.None);
        await storage.UpdateReceiptPaymentAsync(receipt.LocalReceiptId, "Cash", 100m, CancellationToken.None);

        var result = await processor.ProcessAsync(
            CreateReceiptUpdatedEvent(
                "msg-old-failed",
                waiting.CorrelationId!,
                status: "Failed",
                errorMessage: "Старое событие ошибки расчёта"),
            CancellationToken.None);
        var updated = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);

        Assert.True(result.IsProcessed);
        Assert.Equal("Paid", updated!.Status);
    }

    private static IReceiptUpdateProcessor CreateProcessor(ILocalCashDeskStorage storage)
    {
        return new ReceiptUpdateProcessor(
            storage,
            NoopCashOperationLogger.Instance,
            NullLogger<ReceiptUpdateProcessor>.Instance);
    }

    private static ErpReceiptUpdatedEvent CreateReceiptUpdatedEvent(
        string messageId,
        string correlationId,
        decimal finalAmount = 100m,
        string status = "Calculated",
        string? errorMessage = null,
        int receiptId = 1001)
    {
        return new ErpReceiptUpdatedEvent(
            messageId,
            correlationId,
            receiptId,
            TestDataFactory.WorkstationCode,
            status,
            DateTime.UtcNow,
            100m,
            finalAmount,
            0m,
            5m,
            100m - finalAmount,
            null,
            null,
            Array.Empty<int>(),
            errorMessage);
    }

    private static async Task<CashDeskServer.Api.Models.Shifts.CashShift> OpenShiftAsync(ILocalCashDeskStorage storage)
    {
        return await storage.OpenShiftAsync(
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);
    }

    private static async Task<LocalReceipt> CreateDraftWithItemAsync(ILocalCashDeskStorage storage)
    {
        var shift = await OpenShiftAsync(storage);
        var receipt = await storage.CreateDraftReceiptAsync(
            TestDataFactory.CreateDraftReceiptRequest(null, 0m),
            shift.ShiftId,
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);

        return await storage.AddDraftItemAsync(
            receipt.LocalReceiptId,
            new ErpProductDto(1, "Молоко", 50m, "4600000000010"),
            2m,
            CancellationToken.None);
    }

    private static CashDeskSessionState CreateLoggedSession()
    {
        var session = new CashDeskSessionState();
        session.SetCashier("token-test", TestDataFactory.CashierLogin, TestDataFactory.CashierName);
        session.SetWorkstation(TestDataFactory.WorkstationCode);
        return session;
    }

    private static CashController CreateController(
        ILocalCashDeskStorage storage,
        CashDeskSessionState session,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? handler = null)
    {
        var erp = new ErpClient(new HttpClient(new StubHttpMessageHandler(handler ?? HandleErpAsync))
        {
            BaseAddress = new Uri("http://localhost:8081")
        });
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["WORKSTATION_CODE"] = TestDataFactory.WorkstationCode
            })
            .Build();

        return new CashController(erp, session, storage, new WorkstationCodeProvider(config));
    }

    private static Task<HttpResponseMessage> HandleErpAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        return JsonAsync(HttpStatusCode.NotFound, new { error = "Метод ERP не найден" });
    }

    private static Task<HttpResponseMessage> JsonAsync(HttpStatusCode statusCode, object body)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(
            body,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        return Task.FromResult(StubHttpMessageHandler.Json(statusCode, json));
    }
}
