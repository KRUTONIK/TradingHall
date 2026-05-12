using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Integration;

public sealed class MultiWorkstationScenarioTests
{
    [Fact]
    public async Task Server_should_accept_workstation_code_from_each_desktop_and_keep_receipts_separate()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();

        await CashDeskTestHelper.LoginCashierAsync(client, "WS-MULTI-01");
        var workstationOne = await CashDeskTestHelper.EnsureWorkstationAsync(client, "WS-MULTI-01");
        await CashDeskTestHelper.OpenShiftAsync(client);
        var receiptOne = await CashDeskTestHelper.CreateDraftAsync(client);

        await CashDeskTestHelper.LoginCashierAsync(client, "WS-MULTI-02");
        var workstationTwo = await CashDeskTestHelper.EnsureWorkstationAsync(client, "WS-MULTI-02");
        await CashDeskTestHelper.OpenShiftAsync(client);
        var receiptTwo = await CashDeskTestHelper.CreateDraftAsync(client);

        Assert.Equal("WS-MULTI-01", workstationOne.WorkstationCode);
        Assert.Equal("WS-MULTI-02", workstationTwo.WorkstationCode);
        Assert.Equal("WS-MULTI-01", receiptOne.Receipt.WorkstationCode);
        Assert.Equal("WS-MULTI-02", receiptTwo.Receipt.WorkstationCode);
        Assert.NotEqual(receiptOne.Receipt.ShiftId, receiptTwo.Receipt.ShiftId);
    }
}
