using System.Reflection;
using CashDeskServer.Api.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.IntegrationTests;

public sealed class CashDeskApiContractTests
{
    [Fact]
    public void CashController_ShouldExposeFullReceiptLifecycleRoutes()
    {
        var postRoutes = GetRoutes<HttpPostAttribute>(typeof(CashController));
        var getRoutes = GetRoutes<HttpGetAttribute>(typeof(CashController));
        var deleteRoutes = GetRoutes<HttpDeleteAttribute>(typeof(CashController));

        Assert.Equal("api/cash", typeof(CashController).GetCustomAttribute<RouteAttribute>()?.Template);
        Assert.Contains("receipts/draft", postRoutes);
        Assert.Contains("receipts/{localReceiptId}/items", postRoutes);
        Assert.Contains("receipts/{localReceiptId}/calculate", postRoutes);
        Assert.Contains("receipts/{localReceiptId}/pay", postRoutes);
        Assert.Contains("receipts/{localReceiptId}/confirm", postRoutes);
        Assert.Contains("receipts/{localReceiptId}/cancel", postRoutes);
        Assert.Contains("receipts/{localReceiptId}", getRoutes);
        Assert.Contains("receipts/{localReceiptId}/items/{productId:int}", deleteRoutes);
    }

    [Fact]
    public void Server_ShouldContainOnlyErpClientAndNoDirectLoyaltyClient()
    {
        var assembly = typeof(CashController).Assembly;

        Assert.NotNull(assembly.GetType("CashDeskServer.Api.Clients.ErpClient"));
        Assert.Null(assembly.GetType("CashDeskServer.Api.Clients.LoyaltyClient"));
    }

    [Fact]
    public void ServiceControllers_ShouldExposeShiftFiscalEmailAndSyncEndpoints()
    {
        Assert.Contains("open", GetRoutes<HttpPostAttribute>(typeof(ShiftController)));
        Assert.Contains("close", GetRoutes<HttpPostAttribute>(typeof(ShiftController)));
        Assert.Contains("receipts/{localReceiptId}/fiscalize", GetRoutes<HttpPostAttribute>(typeof(FiscalController)));
        Assert.Contains("{localReceiptId}/send-email", GetRoutes<HttpPostAttribute>(typeof(ReceiptEmailController)));
        Assert.Contains("process", GetRoutes<HttpPostAttribute>(typeof(SyncController)));
    }

    private static IReadOnlyCollection<string?> GetRoutes<TAttribute>(Type controllerType)
        where TAttribute : HttpMethodAttribute
    {
        return controllerType.GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .SelectMany(m => m.GetCustomAttributes<TAttribute>())
            .Select(a => a.Template)
            .Where(x => x is not null)
            .ToArray();
    }
}
