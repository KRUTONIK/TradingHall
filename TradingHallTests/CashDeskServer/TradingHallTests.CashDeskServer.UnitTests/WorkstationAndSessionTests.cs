using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests;

public sealed class WorkstationAndSessionTests
{
    [Fact]
    public void WorkstationCodeProvider_should_not_generate_server_workstation_code_without_desktop_header()
    {
        var config = new ConfigurationBuilder().Build();
        var provider = new WorkstationCodeProvider(config);

        Assert.Equal(string.Empty, provider.GetWorkstationCode());
    }

    [Fact]
    public void WorkstationCodeProvider_should_read_workstation_code_from_desktop_header()
    {
        var contextAccessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        contextAccessor.HttpContext.Request.Headers[WorkstationCodeProvider.WorkstationCodeHeader] = " WS-HEADER-01 ";
        contextAccessor.HttpContext.Request.Headers[WorkstationCodeProvider.MachineNameHeader] = " PC-HEADER-01 ";
        var provider = new WorkstationCodeProvider(new ConfigurationBuilder().Build(), contextAccessor);

        Assert.Equal("WS-HEADER-01", provider.GetWorkstationCode());
        Assert.Equal("PC-HEADER-01", provider.GetMachineName());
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

    [Fact]
    public void CashDeskSessionState_should_isolate_cashier_sessions_by_desktop_workstation_header()
    {
        var httpContextAccessor = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        var state = new CashDeskSessionState(httpContextAccessor);

        SetWorkstationHeader(httpContextAccessor, "WS-01");
        state.SetCashier("token-ws-01", "cashier-1", "Кассир 1");
        state.SetWorkstation("WS-01");

        SetWorkstationHeader(httpContextAccessor, "WS-02");
        state.SetCashier("token-ws-02", "cashier-2", "Кассир 2");
        state.SetWorkstation("WS-02");

        Assert.Equal("token-ws-02", state.CashierToken);
        Assert.Equal("cashier-2", state.CashierLogin);
        Assert.Equal("WS-02", state.WorkstationCode);

        SetWorkstationHeader(httpContextAccessor, "WS-01");

        Assert.Equal("token-ws-01", state.CashierToken);
        Assert.Equal("cashier-1", state.CashierLogin);
        Assert.Equal("WS-01", state.WorkstationCode);
    }

    private static void SetWorkstationHeader(HttpContextAccessor accessor, string workstationCode)
    {
        accessor.HttpContext ??= new DefaultHttpContext();
        accessor.HttpContext.Request.Headers[WorkstationCodeProvider.WorkstationCodeHeader] = workstationCode;
    }
}
