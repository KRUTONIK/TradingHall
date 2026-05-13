using System.Net;
using System.Text.Json;
using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Controllers;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Unit;

public sealed class SaleDraftTests
{
    [Fact]
    public async Task CreateDraft_WhenShiftIsOpen_ShouldCreateDraftReceipt()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        await OpenShiftAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.CreateDraft(null, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<CreateDraftReceiptResponse>(ok.Value);
        Assert.False(string.IsNullOrWhiteSpace(response.LocalReceiptId));
        Assert.Equal("Draft", response.Receipt.Status);
        Assert.Equal(0m, response.Receipt.InitialAmount);
        Assert.Equal(0m, response.Receipt.FinalAmount);
        Assert.Equal(0m, response.Receipt.PaidAmount);
        Assert.Equal(0m, response.Receipt.RequestedBonuses);
        Assert.Null(response.Receipt.CustomerPhone);
        Assert.Empty(response.Receipt.Items);
    }

    [Fact]
    public async Task CreateDraft_WhenCashierNotLoggedIn_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var controller = CreateController(scope.CreateStorage(db), new CashDeskSessionState());

        var result = await controller.CreateDraft(TestDataFactory.CreateDraftReceiptRequest(), CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
        Assert.Equal("Сначала нужно войти под кассиром", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task CreateDraft_WhenWorkstationNotReady_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var session = new CashDeskSessionState();
        session.SetCashier("token-test", TestDataFactory.CashierLogin, TestDataFactory.CashierName);
        var controller = CreateController(scope.CreateStorage(db), session);

        var result = await controller.CreateDraft(TestDataFactory.CreateDraftReceiptRequest(), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Сначала нужно проверить рабочее место", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task CreateDraft_WhenShiftNotOpen_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var controller = CreateController(scope.CreateStorage(db), CreateLoggedSession());

        var result = await controller.CreateDraft(TestDataFactory.CreateDraftReceiptRequest(), CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Сначала нужно открыть смену", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task AddItem_WhenReceiptIsDraft_ShouldAddItemAndRecalculateTotal()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.AddItem(
            receipt.LocalReceiptId,
            TestDataFactory.CreateAddItemRequest(productId: 1, quantity: 2m),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var updated = Assert.IsType<LocalReceipt>(ok.Value);
        Assert.Single(updated.Items);
        Assert.Equal(100m, updated.InitialAmount);
        Assert.Equal(100m, updated.FinalAmount);
    }

    [Fact]
    public async Task AddItem_WhenProductIsWeighted_ShouldUseWeightAsQuantity()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.AddItem(
            receipt.LocalReceiptId,
            TestDataFactory.CreateAddItemRequest(productId: 1, quantity: 1.250m),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var updated = Assert.IsType<LocalReceipt>(ok.Value);
        var item = Assert.Single(updated.Items);
        Assert.Equal(1.250m, item.Quantity);
        Assert.Equal(62.500m, item.LineTotal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task AddItem_WhenQuantityIsZeroOrNegative_ShouldReturnError(decimal quantity)
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.AddItem(
            receipt.LocalReceiptId,
            TestDataFactory.CreateAddItemRequest(quantity: quantity),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Количество товара должно быть больше нуля", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task AddItem_WhenReceiptNotFound_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        await OpenShiftAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.AddItem(
            "missing",
            TestDataFactory.CreateAddItemRequest(),
            CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal("Чек не найден", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task AddItem_WhenReceiptIsNotDraft_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var readyReceipt = await CreateReadyForPaymentReceiptAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.AddItem(
            readyReceipt.LocalReceiptId,
            TestDataFactory.CreateAddItemRequest(),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Добавлять товары можно только в черновик чека", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task AddItem_WhenProductNotFoundInErp_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.AddItem(
            receipt.LocalReceiptId,
            TestDataFactory.CreateAddItemRequest(productId: 999999),
            CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal("Товар не найден в ERP", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task AddItemByBarcode_WhenBarcodeIsEmpty_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.AddItemByBarcode(
            receipt.LocalReceiptId,
            TestDataFactory.CreateAddItemByBarcodeRequest(barcode: ""),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Штрихкод не указан", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task UpdateItemQuantity_WhenItemExists_ShouldUpdateQuantityAndTotal()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.UpdateItemQuantity(
            receipt.LocalReceiptId,
            1,
            TestDataFactory.CreateUpdateItemQuantityRequest(3m),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var updated = Assert.IsType<LocalReceipt>(ok.Value);
        Assert.Equal(3m, updated.Items.Single().Quantity);
        Assert.Equal(150m, updated.InitialAmount);
    }

    [Fact]
    public async Task UpdateItemQuantity_WhenQuantityIsZero_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.UpdateItemQuantity(
            receipt.LocalReceiptId,
            1,
            TestDataFactory.CreateUpdateItemQuantityRequest(0m),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Количество товара должно быть больше нуля", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task UpdateItemQuantity_WhenItemNotFound_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.UpdateItemQuantity(
            receipt.LocalReceiptId,
            2,
            TestDataFactory.CreateUpdateItemQuantityRequest(2m),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Позиция чека не найдена", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task DeleteItem_WhenItemExists_ShouldRemoveItemAndRecalculateTotal()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.DeleteItem(receipt.LocalReceiptId, 1, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var updated = Assert.IsType<LocalReceipt>(ok.Value);
        Assert.Empty(updated.Items);
        Assert.Equal(0m, updated.InitialAmount);
    }

    [Fact]
    public async Task DeleteItem_WhenItemNotFound_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.DeleteItem(receipt.LocalReceiptId, 2, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Позиция чека не найдена", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task CalculateDraft_WhenReceiptHasItems_ShouldSendToErpAndWaitForLoyalty()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.CalculateDraft(receipt.LocalReceiptId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<SendReceiptToErpResponse>(ok.Value);
        Assert.Equal("WaitingForLoyalty", response.Receipt.Status);
        Assert.Equal(1001, response.Receipt.ErpReceiptId);
    }

    [Fact]
    public async Task GetReceipt_WhenWaitingAndErpReturnsCalculated_ShouldReturnReadyForPayment()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        var controller = CreateController(
            storage,
            CreateLoggedSession(),
            (request, cancellationToken) =>
            {
                if (request.RequestUri?.AbsolutePath == "/api/sales/1001")
                {
                    return JsonAsync(HttpStatusCode.OK, new
                    {
                        id = 1001,
                        status = "Calculated",
                        initialAmount = 100m,
                        finalAmount = 90m,
                        terminalInfoJson = (string?)null,
                        couponPrintJson = (string?)null,
                        updatedAt = DateTime.UtcNow
                    });
                }

                return HandleErpAsync(request, cancellationToken);
            });

        await controller.CalculateDraft(receipt.LocalReceiptId, CancellationToken.None);

        var result = await controller.GetReceipt(receipt.LocalReceiptId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var updated = Assert.IsType<LocalReceipt>(ok.Value);
        Assert.Equal("ReadyForPayment", updated.Status);
        Assert.Equal(90m, updated.FinalAmount);
    }

    [Fact]
    public async Task CalculateDraft_WhenReceiptIsEmpty_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.CalculateDraft(receipt.LocalReceiptId, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("В чеке нет товаров", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task CalculateDraft_WhenReceiptNotDraft_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyForPaymentReceiptAsync(storage);
        var controller = CreateController(storage, CreateLoggedSession());

        var result = await controller.CalculateDraft(receipt.LocalReceiptId, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Рассчитать можно только черновик чека", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task CalculateDraft_WhenErpUnavailable_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        var controller = CreateController(
            storage,
            CreateLoggedSession(),
            (_, _) => throw new HttpRequestException("ERP down"));

        var result = await controller.CalculateDraft(receipt.LocalReceiptId, CancellationToken.None);

        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status502BadGateway, objectResult.StatusCode);
        Assert.Equal("Не удалось отправить чек в ERP", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task CalculateDraft_WhenErpReturnsDetails_ShouldReturnDetails()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        var controller = CreateController(
            storage,
            CreateLoggedSession(),
            (_, _) => JsonAsync(HttpStatusCode.BadGateway, new
            {
                error = "Не удалось рассчитать чек",
                state = "Failed",
                details = "Недостаточно бонусов для расчёта чека"
            }));

        var result = await controller.CalculateDraft(receipt.LocalReceiptId, CancellationToken.None);

        var objectResult = Assert.IsAssignableFrom<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status502BadGateway, objectResult.StatusCode);
        Assert.Equal("Не удалось отправить чек в ERP", AssertHelper.GetError(result));
        Assert.Equal("Недостаточно бонусов для расчёта чека", AssertHelper.GetDetails(result));
    }

    private static async Task<CashDeskServer.Api.Models.Shifts.CashShift> OpenShiftAsync(ILocalCashDeskStorage storage)
    {
        return await storage.OpenShiftAsync(
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);
    }

    private static async Task<LocalReceipt> CreateDraftAsync(ILocalCashDeskStorage storage)
    {
        var shift = await OpenShiftAsync(storage);
        return await storage.CreateDraftReceiptAsync(
            TestDataFactory.CreateDraftReceiptRequest(),
            shift.ShiftId,
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);
    }

    private static async Task<LocalReceipt> CreateDraftWithItemAsync(ILocalCashDeskStorage storage)
    {
        var receipt = await CreateDraftAsync(storage);
        return await storage.AddDraftItemAsync(
            receipt.LocalReceiptId,
            new ErpProductDto(1, "Молоко", 50m, "4600000000010"),
            2m,
            CancellationToken.None);
    }

    private static async Task<LocalReceipt> CreateReadyForPaymentReceiptAsync(ILocalCashDeskStorage storage)
    {
        var receipt = await CreateDraftWithItemAsync(storage);
        return await storage.MarkDraftCalculatedAsync(
            receipt.LocalReceiptId,
            TestDataFactory.CreateCalculateResult(),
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
        var config = new ConfigurationBuilder().Build();

        return new CashController(erp, session, storage, new WorkstationCodeProvider(config));
    }

    private static Task<HttpResponseMessage> HandleErpAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var path = request.RequestUri?.AbsolutePath;
        if (path == "/api/products")
        {
            return JsonAsync(HttpStatusCode.OK, new[]
            {
                new { id = 1, name = "Молоко", price = 50m, barcode = "4600000000010" }
            });
        }

        if (path == "/api/sales/calculate" || path == "/api/sales/cashdesk/submit")
        {
            return JsonAsync(HttpStatusCode.OK, new
            {
                receiptId = 1001,
                status = path == "/api/sales/cashdesk/submit" ? "WaitingForLoyalty" : "Calculated",
                finalAmount = 100m,
                spentBonuses = 0m,
                earnedBonuses = 5m,
                discountAmount = 0m,
                terminalInfo = (object?)null,
                couponPrint = (object?)null,
                appliedOfferIds = Array.Empty<int>()
            });
        }

        return JsonAsync(HttpStatusCode.NotFound, new { error = "Метод ERP не найден" });
    }

    private static Task<HttpResponseMessage> JsonAsync(HttpStatusCode statusCode, object body)
    {
        var json = JsonSerializer.Serialize(body, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return Task.FromResult(StubHttpMessageHandler.Json(statusCode, json));
    }
}
