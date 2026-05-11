using System.Net;
using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Controllers;
using CashDeskServer.Api.Models.Auth;
using CashDeskServer.Api.State;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests;

public sealed class AuthControllerTests
{
    [Fact]
    public async Task LoginCashier_should_store_token_in_session_state()
    {
        var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(
            StubHttpMessageHandler.Json(
                HttpStatusCode.OK,
                "{\"accessToken\":\"abc\",\"expiresAt\":\"2030-01-01T00:00:00Z\",\"role\":\"Cashier\",\"displayName\":\"Тестовый кассир\"}")));
        var client = new ErpClient(new HttpClient(handler) { BaseAddress = new Uri("http://localhost:8081") });
        var session = new CashDeskSessionState();
        var controller = new AuthController(client, session);

        var result = await controller.LoginCashier(
            new LoginCashierRequest("cashier", "cashier123"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(ok.Value);
        Assert.Equal("abc", session.CashierToken);
        Assert.Equal("cashier", session.CashierLogin);
        Assert.Equal("Тестовый кассир", session.CashierName);
    }

    [Fact]
    public async Task ErpClient_ping_should_return_false_on_transport_error()
    {
        var handler = new StubHttpMessageHandler((_, _) => throw new HttpRequestException("down"));
        var client = new ErpClient(new HttpClient(handler) { BaseAddress = new Uri("http://localhost:8081") });

        var result = await client.PingAsync(CancellationToken.None);

        Assert.False(result);
    }
}
