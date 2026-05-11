using System.Net;
using System.Text;
using System.Text.Json;
using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class DesktopApiRoutingTests
{
    [Fact]
    public async Task Reference_client_should_call_loyalty_desktop_gateway_endpoints()
    {
        var handler = new CapturingHandler(request =>
        {
            var payload = request.RequestUri!.AbsolutePath.EndsWith("/products", StringComparison.Ordinal)
                ? "[{\"id\":1,\"name\":\"Молоко\",\"categoryId\":2,\"price\":95}]"
                : "[{\"id\":2,\"name\":\"Молочные продукты\"}]";
            return Json(payload);
        });
        var client = new ReferenceDataApiClient(new HttpClient(handler) { BaseAddress = new Uri("http://loyalty/") });

        await client.GetProductsAsync("token", CancellationToken.None);
        await client.GetCategoriesAsync("token", CancellationToken.None);

        Assert.Equal(new[]
        {
            "/api/desktop/reference/products",
            "/api/desktop/reference/categories"
        }, handler.Paths);
    }

    [Fact]
    public async Task Sales_client_should_call_loyalty_desktop_gateway_endpoints()
    {
        var handler = new CapturingHandler(request => request.RequestUri!.AbsolutePath switch
        {
            "/api/desktop/workstations/ensure" => Json("{\"workstationCode\":\"WS-01\",\"queueName\":\"desktop.receipts.WS-01\",\"isReady\":true}"),
            "/api/desktop/sales/calculate" => Json("{\"receiptId\":100,\"status\":\"Calculated\",\"finalAmount\":90,\"spentBonuses\":0,\"earnedBonuses\":1,\"discountAmount\":10,\"terminalInfo\":null,\"couponPrint\":null,\"appliedOfferIds\":[]}"),
            "/api/desktop/sales/confirm" => Json("{\"receiptId\":100,\"status\":\"Confirmed\",\"message\":\"ok\",\"couponPrint\":null,\"couponPrints\":[]}"),
            "/api/desktop/sales/rollback" => Json("{\"receiptId\":100,\"status\":\"RolledBack\",\"message\":\"ok\",\"couponPrint\":null,\"couponPrints\":[]}"),
            "/api/desktop/sales/receipts/100" => Json("{\"id\":100,\"status\":\"Calculated\",\"deviceCode\":\"POS\",\"initialAmount\":100,\"finalAmount\":90,\"requestedBonuses\":0,\"customerPhoneSnapshot\":null,\"terminalInfoJson\":null,\"couponPrintJson\":null}"),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        });
        var client = new SalesApiClient(new HttpClient(handler) { BaseAddress = new Uri("http://loyalty/") });

        await client.EnsureWorkstationAsync("WS-01", "PC", "token", CancellationToken.None);
        await client.CalculateAsync(new CalculatePurchaseRequestModel("POS", "+79990001122", 95m, null, 0m, "WS-01", new[] { new PurchaseItemInput(1, 1m, 95m, 2) }), "token", CancellationToken.None);
        await client.ConfirmAsync(100, "WS-01", "token", CancellationToken.None);
        await client.RollbackAsync(100, "WS-01", "test", "token", CancellationToken.None);
        await client.GetReceiptAsync(100, "token", CancellationToken.None);

        Assert.Equal(new[]
        {
            "/api/desktop/workstations/ensure",
            "/api/desktop/sales/calculate",
            "/api/desktop/sales/confirm",
            "/api/desktop/sales/rollback",
            "/api/desktop/sales/receipts/100"
        }, handler.Paths);
    }

    private sealed class CapturingHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;
        public List<string> Paths { get; } = new();

        public CapturingHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
        {
            _respond = respond;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Paths.Add(request.RequestUri!.AbsolutePath);
            return Task.FromResult(_respond(request));
        }
    }

    private static HttpResponseMessage Json(string json)
        => new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
}
