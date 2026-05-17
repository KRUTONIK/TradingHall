using System.Net;
using System.Text.Json;
using CashDeskServer.Api.Models.Admin;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Integration;

public sealed class AdminHistoryScenarioTests
{
    [Fact]
    public async Task AdminHistory_WhenSaleCompleted_ShouldReturnShiftReceiptOperationsAndSummary()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();

        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        var draft = await CashDeskTestHelper.CreateDraftAsync(client);
        await CashDeskTestHelper.AddItemAsync(client, draft.LocalReceiptId, productId: 1, quantity: 2m);
        var calculation = await CashDeskTestHelper.CalculateDraftAsync(client, draft.LocalReceiptId);
        await CashDeskTestHelper.PayAsync(client, draft.LocalReceiptId, amount: calculation.Receipt.FinalAmount);
        var confirmation = await CashDeskTestHelper.ConfirmPaidAsync(client, draft.LocalReceiptId);
        await CashDeskTestHelper.FiscalizeAsync(client, draft.LocalReceiptId);
        await CashDeskTestHelper.PrintAsync(client, draft.LocalReceiptId);
        var invoice = await CashDeskTestHelper.CreateInvoiceAsync(client, draft.LocalReceiptId);
        await CashDeskTestHelper.PrintInvoiceAsync(client, invoice.Invoice.InvoiceNumber);

        await CashDeskTestHelper.LoginManagerAsync(client);

        var shiftsResponse = await client.GetAsync("/api/admin/shifts");
        Assert.Equal(HttpStatusCode.OK, shiftsResponse.StatusCode);
        var shifts = await AssertHelper.ReadJsonAsync<IReadOnlyCollection<AdminShiftDto>>(shiftsResponse);
        var shift = Assert.Single(shifts);

        var shiftDetailsResponse = await client.GetAsync($"/api/admin/shifts/{shift.ShiftId}");
        Assert.Equal(HttpStatusCode.OK, shiftDetailsResponse.StatusCode);
        var shiftDetails = await AssertHelper.ReadJsonAsync<AdminShiftDetailsDto>(shiftDetailsResponse);

        var receiptDetailsResponse = await client.GetAsync($"/api/admin/receipts/{draft.LocalReceiptId}");
        Assert.Equal(HttpStatusCode.OK, receiptDetailsResponse.StatusCode);
        var receiptDetails = await AssertHelper.ReadJsonAsync<AdminReceiptDetailsDto>(receiptDetailsResponse);

        var operationsResponse = await client.GetAsync($"/api/admin/operations?localReceiptId={draft.LocalReceiptId}");
        Assert.Equal(HttpStatusCode.OK, operationsResponse.StatusCode);
        var operations = await AssertHelper.ReadJsonAsync<IReadOnlyCollection<AdminOperationLogDto>>(operationsResponse);

        var receiptsResponse = await client.GetAsync("/api/admin/receipts?dateFrom=2000-01-01&dateTo=2099-12-31");
        Assert.Equal(HttpStatusCode.OK, receiptsResponse.StatusCode);
        var receiptsJson = await receiptsResponse.Content.ReadAsStringAsync();
        using var receiptsDocument = JsonDocument.Parse(receiptsJson);
        Assert.DoesNotContain("customerPhone", receiptsJson, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(draft.LocalReceiptId, receiptsDocument.RootElement[0].GetProperty("localReceiptId").GetString());

        var summaryResponse = await client.GetAsync("/api/admin/summary");
        Assert.Equal(HttpStatusCode.OK, summaryResponse.StatusCode);
        var summary = await AssertHelper.ReadJsonAsync<AdminSummaryDto>(summaryResponse);

        Assert.Equal(draft.LocalReceiptId, shiftDetails.Receipts.Single().LocalReceiptId);
        Assert.Equal(calculation.Receipt.FinalAmount, shiftDetails.Receipts.Single().FinalAmount);
        Assert.Equal(draft.LocalReceiptId, receiptDetails.Receipt.LocalReceiptId);
        Assert.NotNull(receiptDetails.Invoice);
        Assert.Equal(invoice.Invoice.InvoiceNumber, receiptDetails.Invoice.InvoiceNumber);
        Assert.Contains(operations, x => x.OperationType == "PaymentAccepted");
        Assert.Contains(operations, x => x.OperationType == "ReceiptConfirmed");
        Assert.Contains(operations, x => x.OperationType == "Fiscalized");
        Assert.Contains(operations, x => x.OperationType == "InvoiceCreated");
        Assert.Equal(1, summary.TotalReceipts);
        Assert.Equal(confirmation.Receipt.FinalAmount, summary.TotalAmount);
        Assert.Equal(1, summary.FiscalizedReceipts);
        Assert.Equal(1, summary.InvoicesCreated);
    }

    [Fact]
    public async Task AdminHistory_WhenShiftDoesNotExist_ShouldReturnNotFound()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginManagerAsync(client);

        var response = await client.GetAsync("/api/admin/shifts/missing");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Смена не найдена", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task AdminHistory_WhenReceiptDoesNotExist_ShouldReturnNotFound()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginManagerAsync(client);

        var response = await client.GetAsync("/api/admin/receipts/missing");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Чек не найден", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task AdminHistory_WhenPeriodIsEmpty_ShouldReturnEmptyShiftList()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginManagerAsync(client);

        var response = await client.GetAsync("/api/admin/shifts?dateFrom=2099-01-01T00:00:00Z&dateTo=2099-01-02T00:00:00Z");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var shifts = await AssertHelper.ReadJsonAsync<IReadOnlyCollection<AdminShiftDto>>(response);
        Assert.Empty(shifts);
    }

    [Fact]
    public async Task AdminHistory_WhenReceiptPeriodIsInvalid_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginManagerAsync(client);

        var response = await client.GetAsync("/api/admin/receipts?dateFrom=2026-05-14&dateTo=2026-05-13");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Дата начала не может быть больше даты окончания", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task AdminHistory_WhenRoleIsCashier_ShouldReturnForbidden()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginCashierAsync(client);

        var response = await client.GetAsync("/api/admin/shifts");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Для этого действия нужны права администратора", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task AdminHistory_WhenOperationsReceiptIsUnknown_ShouldReturnEmptyList()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginManagerAsync(client);

        var response = await client.GetAsync("/api/admin/operations?localReceiptId=missing");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var operations = await AssertHelper.ReadJsonAsync<IReadOnlyCollection<AdminOperationLogDto>>(response);
        Assert.Empty(operations);
    }
}
