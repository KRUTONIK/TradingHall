using System.Net;
using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Controllers;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests;

public sealed class CashControllerTests
{
    [Fact]
    public async Task Calculate_should_require_logged_in_cashier()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var controller = CreateController(scope.CreateStorage(db), new CashDeskSessionState());

        var result = await controller.Calculate(
            new CashCalculateRequest("POS", "+7999", 10m, null, 0m, new[] { new CashItemRequest(1, 1, 10m) }),
            CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task ConfirmPaid_should_require_logged_in_cashier()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var controller = CreateController(scope.CreateStorage(db), new CashDeskSessionState());

        var result = await controller.ConfirmPaid(
            new ConfirmPaidRequest("local-1"),
            CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task Rollback_should_require_logged_in_cashier()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var controller = CreateController(scope.CreateStorage(db), new CashDeskSessionState());

        var result = await controller.Rollback(
            new RollbackWorkflowRequest("local-1", null, "Отмена"),
            CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task GetProductByBarcode_WhenProductExists_ShouldReturnProductFromErp()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var session = CreateLoggedSession();
        string? requestedPath = null;
        var controller = CreateController(
            scope.CreateStorage(db),
            session,
            (request, _) =>
            {
                requestedPath = request.RequestUri?.AbsolutePath;
                return Task.FromResult(StubHttpMessageHandler.Json(
                    HttpStatusCode.OK,
                    """
                    {
                      "id": 1,
                      "name": "Молоко",
                      "price": 95,
                      "barcode": "100000000001"
                    }
                    """));
            });

        var result = await controller.GetProductByBarcode("100000000001", CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var product = Assert.IsType<ErpProductDto>(ok.Value);
        Assert.Equal(1, product.Id);
        Assert.Equal("100000000001", product.Barcode);
        Assert.Equal("/api/products/by-barcode/100000000001", requestedPath);
    }

    [Fact]
    public async Task GetProductByBarcode_WhenProductDoesNotExist_ShouldReturnNotFound()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var controller = CreateController(
            scope.CreateStorage(db),
            CreateLoggedSession(),
            (_, _) => Task.FromResult(StubHttpMessageHandler.Json(
                HttpStatusCode.NotFound,
                """{"error":"Товар со штрихкодом 999 не найден"}""")));

        var result = await controller.GetProductByBarcode("999", CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task ErpClient_ping_should_return_false_on_transport_error()
    {
        var handler = new StubHttpMessageHandler((_, _) => throw new HttpRequestException("down"));
        var client = new ErpClient(new HttpClient(handler) { BaseAddress = new Uri("http://localhost:8081") });

        var result = await client.PingAsync(CancellationToken.None);

        Assert.False(result);
    }

    private static CashController CreateController(
        CashDeskServer.Api.Infrastructure.Persistence.ILocalCashDeskStorage storage,
        CashDeskSessionState session,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? handler = null)
    {
        var erp = new ErpClient(new HttpClient(new StubHttpMessageHandler(handler ?? ((_, _) =>
            Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, "{}")))))
        {
            BaseAddress = new Uri("http://localhost:8081")
        });
        var provider = new WorkstationCodeProvider(new ConfigurationBuilder().Build());

        return new CashController(erp, session, storage, provider);
    }

    private static CashDeskSessionState CreateLoggedSession()
    {
        var session = new CashDeskSessionState();
        session.SetCashier("token-test", "cashier", "Кассир");
        return session;
    }
}
