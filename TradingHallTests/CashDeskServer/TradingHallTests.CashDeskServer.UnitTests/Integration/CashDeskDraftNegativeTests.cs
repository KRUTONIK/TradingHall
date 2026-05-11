using System.Net;
using System.Net.Http.Json;
using CashDeskServer.Api.Models.Cash;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Integration;

public sealed class CashDeskDraftNegativeTests
{
    [Fact]
    public async Task CreateDraft_WhenShiftIsNotOpen_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginCashierAsync(client);
        await CashDeskTestHelper.EnsureWorkstationAsync(client);

        var response = await client.PostAsJsonAsync(
            "/api/cash/receipts/draft",
            TestDataFactory.CreateDraftReceiptRequest());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Сначала нужно открыть смену", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task CreateDraft_WhenBodyIsEmpty_ShouldReturnDraftReceipt()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);

        var response = await client.PostAsync("/api/cash/receipts", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var draft = await AssertHelper.ReadJsonAsync<CreateDraftReceiptResponse>(response);
        Assert.False(string.IsNullOrWhiteSpace(draft.LocalReceiptId));
        Assert.Equal("Draft", draft.Receipt.Status);
        Assert.Equal(0m, draft.Receipt.InitialAmount);
        Assert.Equal(0m, draft.Receipt.FinalAmount);
        Assert.Equal(0m, draft.Receipt.PaidAmount);
        Assert.Equal(0m, draft.Receipt.RequestedBonuses);
        Assert.Null(draft.Receipt.CustomerPhone);
        Assert.Empty(draft.Receipt.Items);
    }

    [Fact]
    public async Task AddItem_WhenReceiptDoesNotExist_ShouldReturnNotFound()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);

        var response = await client.PostAsJsonAsync(
            "/api/cash/receipts/missing/items",
            TestDataFactory.CreateAddItemRequest());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Чек не найден", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task AddItem_WhenQuantityIsZero_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        var draft = await CashDeskTestHelper.CreateDraftAsync(client);

        var response = await client.PostAsJsonAsync(
            $"/api/cash/receipts/{draft.LocalReceiptId}/items",
            TestDataFactory.CreateAddItemRequest(quantity: 0m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Количество товара должно быть больше нуля", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task UpdateItem_WhenReceiptAlreadyCalculated_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        var calculation = await CreateCalculatedDraftAsync(client);

        var response = await client.PutAsJsonAsync(
            $"/api/cash/receipts/{calculation.Receipt.LocalReceiptId}/items/1",
            TestDataFactory.CreateUpdateItemQuantityRequest(2m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Изменять товары можно только в черновике чека", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task DeleteItem_WhenReceiptAlreadyCalculated_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        var calculation = await CreateCalculatedDraftAsync(client);

        var response = await client.DeleteAsync($"/api/cash/receipts/{calculation.Receipt.LocalReceiptId}/items/1");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Удалять товары можно только из черновика чека", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task CalculateDraft_WhenReceiptIsEmpty_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        var draft = await CashDeskTestHelper.CreateDraftAsync(client);

        var response = await client.PostAsync($"/api/cash/receipts/{draft.LocalReceiptId}/calculate", content: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("В чеке нет товаров", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task CalculateDraft_WhenReceiptDoesNotExist_ShouldReturnNotFound()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);

        var response = await client.PostAsync("/api/cash/receipts/missing/calculate", content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Чек не найден", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task Pay_WhenReceiptIsDraft_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        var draft = await CashDeskTestHelper.CreateDraftAsync(client);

        var response = await client.PostAsJsonAsync(
            "/api/cash/pay",
            TestDataFactory.CreatePayRequest(draft.LocalReceiptId));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Чек ещё не готов к оплате", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task ConfirmPaid_WhenReceiptIsReadyForPayment_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        var calculation = await CreateCalculatedDraftAsync(client);

        var response = await client.PostAsJsonAsync(
            "/api/cash/confirm-paid",
            TestDataFactory.CreateConfirmPaidRequest(calculation.Receipt.LocalReceiptId));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Сначала оплатите чек", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task Fiscalize_WhenReceiptIsNotConfirmed_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        var calculation = await CreateCalculatedDraftAsync(client);

        var response = await client.PostAsync(
            $"/api/fiscal/receipts/{calculation.Receipt.LocalReceiptId}/fiscalize",
            content: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Фискализировать можно только подтверждённый чек", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task CloseShift_WhenDraftReceiptExists_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        await CashDeskTestHelper.CreateDraftAsync(client);

        var response = await client.PostAsync("/api/shifts/close", content: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Нельзя закрыть смену, пока есть незавершённые или несинхронизированные чеки", await AssertHelper.ReadErrorAsync(response));
    }

    private static async Task<CashDeskServer.Api.Models.Cash.CalculateReceiptResponse> CreateCalculatedDraftAsync(HttpClient client)
    {
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        var draft = await CashDeskTestHelper.CreateDraftAsync(client);
        await CashDeskTestHelper.AddItemAsync(client, draft.LocalReceiptId, productId: 1, quantity: 1m);
        return await CashDeskTestHelper.CalculateDraftAsync(client, draft.LocalReceiptId);
    }
}
