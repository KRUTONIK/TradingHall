using System.Net;
using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Controllers;
using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests;

public sealed class WorkstationControllerTests
{
    [Fact]
    public async Task Ensure_should_require_logged_in_cashier()
    {
        var erp = CreateErpClient("{}");
        var controller = new WorkstationController(
            erp,
            new WorkstationCodeProvider(new ConfigurationBuilder().Build()),
            new CashDeskSessionState());

        var result = await controller.Ensure(CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task Ensure_should_cache_workstation_code_when_successful()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["WORKSTATION_CODE"] = "WS-CACHED" })
            .Build();
        var session = new CashDeskSessionState();
        session.SetCashier("token-1", "cashier", "Тестовый кассир");
        var erp = CreateErpClient("{\"workstationCode\":\"WS-CACHED\",\"queueName\":\"cashdesk.WS-CACHED\",\"isReady\":true}");
        var controller = new WorkstationController(erp, new WorkstationCodeProvider(config), session);

        var result = await controller.Ensure(CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("WS-CACHED", session.WorkstationCode);
    }

    [Fact]
    public void Current_should_return_generated_and_cached_state()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["WORKSTATION_CODE"] = "WS-CURRENT" })
            .Build();
        var session = new CashDeskSessionState();
        session.SetWorkstation("WS-CURRENT");
        var erp = CreateErpClient("{}");
        var controller = new WorkstationController(erp, new WorkstationCodeProvider(config), session);

        var result = controller.Current();

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(ok.Value);
    }

    private static ErpClient CreateErpClient(string json)
    {
        return new ErpClient(new HttpClient(new StubHttpMessageHandler((_, _) =>
            Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, json))))
        {
            BaseAddress = new Uri("http://localhost:8081")
        });
    }
}
