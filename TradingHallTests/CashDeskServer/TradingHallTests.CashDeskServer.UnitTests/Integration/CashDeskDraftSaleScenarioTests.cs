using CashDeskServer.Api.Models.Cash;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Integration;

public sealed class CashDeskDraftSaleScenarioTests
{
    [Fact]
    public async Task FullDraftScenario_WhenDataIsCorrect_ShouldCompleteSale()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();

        await CashDeskTestHelper.LoginCashierAsync(client);
        await CashDeskTestHelper.EnsureWorkstationAsync(client);
        await CashDeskTestHelper.OpenShiftAsync(client);

        var draft = await CashDeskTestHelper.CreateDraftAsync(client);
        var afterFirstItem = await CashDeskTestHelper.AddItemAsync(client, draft.LocalReceiptId, productId: 1, quantity: 1m);
        var afterQuantityUpdate = await CashDeskTestHelper.UpdateItemAsync(client, draft.LocalReceiptId, productId: 1, quantity: 3m);
        var afterSecondItem = await CashDeskTestHelper.AddItemAsync(client, draft.LocalReceiptId, productId: 2, quantity: 1m);
        var afterDeleteSecondItem = await CashDeskTestHelper.DeleteItemAsync(client, draft.LocalReceiptId, productId: 2);
        var calculation = await CashDeskTestHelper.CalculateDraftAsync(client, draft.LocalReceiptId);
        var payment = await CashDeskTestHelper.PayAsync(client, draft.LocalReceiptId, amount: calculation.Receipt.FinalAmount);
        var confirmation = await CashDeskTestHelper.ConfirmPaidAsync(client, draft.LocalReceiptId);
        var fiscal = await CashDeskTestHelper.FiscalizeAsync(client, draft.LocalReceiptId);
        var print = await CashDeskTestHelper.PrintAsync(client, draft.LocalReceiptId);
        var close = await CashDeskTestHelper.CloseShiftAsync(client);

        Assert.Equal("Draft", draft.Receipt.Status);
        Assert.True(afterFirstItem.InitialAmount > 0);
        Assert.True(afterQuantityUpdate.InitialAmount > afterFirstItem.InitialAmount);
        Assert.Equal(2, afterSecondItem.Items.Count);
        Assert.Single(afterDeleteSecondItem.Items);
        Assert.DoesNotContain(afterDeleteSecondItem.Items, x => x.ProductId == 2);
        Assert.Equal("ReadyForPayment", calculation.Receipt.Status);
        Assert.Equal("Paid", payment.Receipt.Status);
        Assert.Equal("Confirmed", confirmation.Receipt.Status);
        Assert.Equal("Fiscalized", fiscal.Receipt.FiscalStatus);
        Assert.Contains("КАССОВЫЙ ЧЕК", print.ReceiptText);
        Assert.NotNull(close.ClosedAt);
        Assert.Equal(1, close.TotalReceipts);
    }
}
