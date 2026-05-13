using CashDeskDesktop.App;
using CashDeskDesktop.App.Api;
using CashDeskDesktop.App.Models;
using Xunit;

namespace TradingHallTests.CashDeskDesktopTests.UnitTests;

public sealed class CashDeskDesktopClientTests
{
    [Fact]
    public void ClientConfig_ShouldHaveSafeDefaults()
    {
        var config = new ClientConfig();

        Assert.Equal("http://localhost:8083", config.CashDeskApi.BaseUrl);
        Assert.Equal("WS-TEST-01", config.Workstation.WorkstationCode);
    }

    [Fact]
    public void ApiException_ShouldKeepDiagnosticContext()
    {
        var exception = new ApiException(
            "Ошибка API",
            statusCode: 502,
            details: "ERP недоступна",
            endpoint: "/api/cash/pay",
            responseBody: "{\"error\":\"bad gateway\"}");

        Assert.Equal(502, exception.StatusCode);
        Assert.Equal("ERP недоступна", exception.Details);
        Assert.Equal("/api/cash/pay", exception.Endpoint);
        Assert.Contains("bad gateway", exception.ResponseBody);
    }

    [Fact]
    public void LoginResponse_ShouldTreatManagerAndAdminAsAdministrators()
    {
        Assert.True(new LoginResponse { Role = "Manager" }.IsAdmin);
        Assert.True(new LoginResponse { Role = "Admin" }.IsAdmin);
        Assert.False(new LoginResponse { Role = "Cashier" }.IsAdmin);
    }

    [Fact]
    public void ReceiptItemDto_ShouldCalculateLineTotal()
    {
        var item = new ReceiptItemDto { ProductId = 1, Quantity = 2.5m, Price = 40m };

        Assert.Equal(100m, item.LineTotal);
    }
}
