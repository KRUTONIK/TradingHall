using System.Net;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Integration;

public sealed class InvoiceNegativeTests
{
    [Fact]
    public async Task CreateInvoice_WhenReceiptDoesNotExist_ShouldReturnNotFound()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/api/invoices/from-receipt/missing", content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Чек не найден", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task CreateInvoice_WhenReceiptIsDraft_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        var draft = await CashDeskTestHelper.CreateDraftAsync(client);

        var response = await client.PostAsync($"/api/invoices/from-receipt/{draft.LocalReceiptId}", content: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Накладную можно создать только по завершённому чеку", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task CreateInvoice_WhenReceiptIsPaid_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        var paidReceiptId = await CreatePaidReceiptAsync(client);

        var response = await client.PostAsync($"/api/invoices/from-receipt/{paidReceiptId}", content: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Накладную можно создать только по завершённому чеку", await AssertHelper.ReadErrorAsync(response));
    }

    [Fact]
    public async Task CreateInvoice_WhenInvoiceAlreadyExists_ShouldNotCreateDuplicate()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        var confirmedReceiptId = await CreateConfirmedReceiptAsync(client);

        var first = await CashDeskTestHelper.CreateInvoiceAsync(client, confirmedReceiptId);
        var second = await CashDeskTestHelper.CreateInvoiceAsync(client, confirmedReceiptId);
        var currentShiftInvoices = await CashDeskTestHelper.GetCurrentShiftInvoicesAsync(client);

        Assert.Equal(first.Invoice.InvoiceNumber, second.Invoice.InvoiceNumber);
        Assert.Equal("Накладная по этому чеку уже создана", second.Message);
        Assert.Single(currentShiftInvoices);
    }

    [Fact]
    public async Task PrintInvoice_WhenInvoiceDoesNotExist_ShouldReturnNotFound()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/invoices/INV-00000000-000001/print");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Накладная не найдена", await AssertHelper.ReadErrorAsync(response));
    }

    private static async Task<string> CreatePaidReceiptAsync(HttpClient client)
    {
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        var draft = await CashDeskTestHelper.CreateDraftAsync(client);
        await CashDeskTestHelper.AddItemAsync(client, draft.LocalReceiptId, productId: 1, quantity: 1m);
        var calculation = await CashDeskTestHelper.CalculateDraftAsync(client, draft.LocalReceiptId);
        await CashDeskTestHelper.PayAsync(client, draft.LocalReceiptId, amount: calculation.Receipt.FinalAmount);
        return draft.LocalReceiptId;
    }

    private static async Task<string> CreateConfirmedReceiptAsync(HttpClient client)
    {
        var localReceiptId = await CreatePaidReceiptAsync(client);
        await CashDeskTestHelper.ConfirmPaidAsync(client, localReceiptId);
        return localReceiptId;
    }
}
