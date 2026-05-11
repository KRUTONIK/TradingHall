using System.Net;
using CashDeskServer.Api.Models.Cash;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Integration;

public sealed class CashDeskScenarioTests
{
    [Fact]
    public async Task FullScenario_WhenDataIsCorrect_ShouldCompleteSale()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();

        var login = await AuthTestHelper.LoginCashierAsync(client);
        var workstation = await CashDeskTestHelper.EnsureWorkstationAsync(client);
        var shift = await CashDeskTestHelper.OpenShiftAsync(client);
        var calculation = await CashDeskTestHelper.CalculateReceiptAsync(client);
        var payment = await CashDeskTestHelper.PayReceiptAsync(client, calculation.Receipt.LocalReceiptId);
        var confirmation = await CashDeskTestHelper.ConfirmPaidAsync(client, calculation.Receipt.LocalReceiptId);
        var fiscal = await CashDeskTestHelper.FiscalizeAsync(client, calculation.Receipt.LocalReceiptId);
        var print = await CashDeskTestHelper.PrintAsync(client, calculation.Receipt.LocalReceiptId);
        var historyResponse = await client.GetAsync("/api/cash/receipts/current-shift");
        var close = await CashDeskTestHelper.CloseShiftAsync(client);

        Assert.False(string.IsNullOrWhiteSpace(login.AccessToken));
        Assert.True(workstation.IsReady);
        Assert.Equal("Open", shift.Status);
        Assert.Equal("ReadyForPayment", calculation.Receipt.Status);
        Assert.Equal("Paid", payment.Receipt.Status);
        Assert.Equal("Confirmed", confirmation.Receipt.Status);
        Assert.Equal("Fiscalized", fiscal.Receipt.FiscalStatus);
        Assert.Contains("КАССОВЫЙ ЧЕК", print.ReceiptText);
        Assert.Contains("Спасибо за покупку!", print.ReceiptText);

        Assert.Equal(HttpStatusCode.OK, historyResponse.StatusCode);
        var history = await AssertHelper.ReadJsonAsync<List<LocalReceiptHistoryItem>>(historyResponse);
        Assert.Single(history);
        Assert.Equal(calculation.Receipt.LocalReceiptId, history[0].LocalReceiptId);

        Assert.Equal(1, close.TotalReceipts);
        Assert.Equal(100m, close.TotalAmount);
        Assert.NotNull(close.ClosedAt);
    }
}
