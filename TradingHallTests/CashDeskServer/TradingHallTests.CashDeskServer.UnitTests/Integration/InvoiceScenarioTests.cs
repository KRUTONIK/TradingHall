using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Integration;

public sealed class InvoiceScenarioTests
{
    [Fact]
    public async Task InvoiceScenario_WhenReceiptConfirmed_ShouldCreateAndPrintInvoice()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();

        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        var draft = await CashDeskTestHelper.CreateDraftAsync(client);
        await CashDeskTestHelper.AddItemAsync(client, draft.LocalReceiptId, productId: 1, quantity: 1m);
        var calculation = await CashDeskTestHelper.CalculateDraftAsync(client, draft.LocalReceiptId);
        await CashDeskTestHelper.PayAsync(client, draft.LocalReceiptId, amount: calculation.Receipt.FinalAmount);
        await CashDeskTestHelper.ConfirmPaidAsync(client, draft.LocalReceiptId);

        var invoiceResponse = await CashDeskTestHelper.CreateInvoiceAsync(client, draft.LocalReceiptId);
        var print = await CashDeskTestHelper.PrintInvoiceAsync(client, invoiceResponse.Invoice.InvoiceNumber);
        var invoiceByNumber = await CashDeskTestHelper.GetInvoiceAsync(client, invoiceResponse.Invoice.InvoiceNumber);
        var invoiceByReceipt = await CashDeskTestHelper.GetInvoiceByReceiptAsync(client, draft.LocalReceiptId);
        var currentShiftInvoices = await CashDeskTestHelper.GetCurrentShiftInvoicesAsync(client);

        Assert.StartsWith("INV-", invoiceResponse.Invoice.InvoiceNumber);
        Assert.Contains("ТОВАРНАЯ НАКЛАДНАЯ", print.InvoiceText);
        Assert.Contains(draft.LocalReceiptId, print.InvoiceText);
        Assert.Contains(invoiceResponse.Invoice.TotalAmount.ToString("0.00"), print.InvoiceText);
        Assert.Equal("Printed", invoiceByNumber.Status);
        Assert.NotNull(invoiceByNumber.PrintedAt);
        Assert.Equal(invoiceResponse.Invoice.InvoiceNumber, invoiceByReceipt.InvoiceNumber);
        Assert.Contains(currentShiftInvoices, x => x.InvoiceNumber == invoiceResponse.Invoice.InvoiceNumber);
    }
}
