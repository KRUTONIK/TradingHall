using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests;

public sealed class WorkstationAndSessionTests
{
    [Fact]
    public void WorkstationCodeProvider_should_return_configured_code_when_present()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["WORKSTATION_CODE"] = "WS-TEST-CONFIG" })
            .Build();

        var provider = new WorkstationCodeProvider(config);

        Assert.Equal("WS-TEST-CONFIG", provider.GetWorkstationCode());
    }

    [Fact]
    public void CashDeskSessionState_should_store_token_and_workstation_code()
    {
        var state = new CashDeskSessionState();

        state.SetCashier("token-1", "cashier", "Тестовый кассир");
        state.SetWorkstation("WS-01");

        Assert.Equal("token-1", state.CashierToken);
        Assert.Equal("cashier", state.CashierLogin);
        Assert.Equal("Тестовый кассир", state.CashierName);
        Assert.Equal("WS-01", state.WorkstationCode);
    }
}
