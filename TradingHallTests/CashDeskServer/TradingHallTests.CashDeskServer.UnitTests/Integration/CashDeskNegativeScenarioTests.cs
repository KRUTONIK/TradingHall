using System.Net;
using System.Net.Http.Json;
using CashDeskServer.Api.Models.Cash;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Integration;

public sealed class CashDeskNegativeScenarioTests
{
    [Fact]
    public async Task Calculate_WhenCashierIsNotLoggedIn_ShouldReturnUnauthorized()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/cash/calculate", TestDataFactory.CreateCalculateRequest());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Сначала войдите под кассиром", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task Calculate_WhenWorkstationIsNotBound_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await AuthTestHelper.LoginCashierAsync(client);

        var response = await client.PostAsJsonAsync("/api/cash/calculate", TestDataFactory.CreateCalculateRequest());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Рабочее место кассы ещё не привязано", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task Calculate_WhenShiftIsNotOpen_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await AuthTestHelper.LoginCashierAsync(client);
        await CashDeskTestHelper.EnsureWorkstationAsync(client);

        var response = await client.PostAsJsonAsync("/api/cash/calculate", TestDataFactory.CreateCalculateRequest());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Сначала откройте смену", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task Calculate_WhenProductDoesNotExist_ShouldReturnErpError()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);

        var response = await client.PostAsJsonAsync(
            "/api/cash/calculate",
            TestDataFactory.CreateCalculateRequest(productId: 999999));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Товар не найден", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task Pay_WhenLocalReceiptIdIsWrong_ShouldReturnNotFound()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);

        var response = await client.PostAsJsonAsync(
            "/api/cash/pay",
            TestDataFactory.CreatePayRequest("missing"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Чек не найден", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task ConfirmPaid_WhenReceiptIsNotPaid_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        var calculation = await CashDeskTestHelper.CalculateReceiptAsync(client);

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
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        var calculation = await CashDeskTestHelper.CalculateReceiptAsync(client);
        await CashDeskTestHelper.PayReceiptAsync(client, calculation.Receipt.LocalReceiptId);

        var response = await client.PostAsync(
            $"/api/fiscal/receipts/{calculation.Receipt.LocalReceiptId}/fiscalize",
            content: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Фискализировать можно только подтверждённый чек", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task CloseShift_WhenReceiptIsNotFinished_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        await CashDeskTestHelper.CalculateReceiptAsync(client);

        var response = await client.PostAsync("/api/shifts/close", content: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Нельзя закрыть смену, пока есть незавершённые или несинхронизированные чеки", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task CloseShift_WhenShiftIsNotOpen_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await AuthTestHelper.LoginCashierAsync(client);
        await CashDeskTestHelper.EnsureWorkstationAsync(client);

        var response = await client.PostAsync("/api/shifts/close", content: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Сейчас нет открытой смены", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task Print_WhenReceiptDoesNotExist_ShouldReturnNotFound()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/fiscal/receipts/missing/print");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Чек не найден", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task Rollback_WhenReceiptDoesNotExist_ShouldReturnNotFound()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);

        var response = await client.PostAsJsonAsync(
            "/api/cash/rollback",
            new RollbackWorkflowRequest("missing", null, "Отмена"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Чек не найден", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task Rollback_WhenReceiptAlreadyConfirmed_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        var calculation = await CashDeskTestHelper.CalculateReceiptAsync(client);
        await CashDeskTestHelper.PayReceiptAsync(client, calculation.Receipt.LocalReceiptId);
        await CashDeskTestHelper.ConfirmPaidAsync(client, calculation.Receipt.LocalReceiptId);

        var response = await client.PostAsJsonAsync(
            "/api/cash/rollback",
            new RollbackWorkflowRequest(calculation.Receipt.LocalReceiptId, null, "Повторная отмена"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Покупка уже подтверждена", await AssertHelper.ReadErrorAsync(response));
    }
}
