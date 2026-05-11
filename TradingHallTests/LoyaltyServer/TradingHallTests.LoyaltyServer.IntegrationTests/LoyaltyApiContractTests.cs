using System.Reflection;
using LoyaltyServer.Api.Controllers;
using LoyaltyServer.Api.Controllers.Desktop;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace TradingHallTests.LoyaltyServerTests.IntegrationTests;

public sealed class LoyaltyApiContractTests
{
    [Fact]
    public void MobileController_ShouldExposeOnlyProfileHistoryAndOffers()
    {
        var routes = GetHttpGetRoutes(typeof(MobileController));

        Assert.Equal("api/mobile", typeof(MobileController).GetCustomAttribute<RouteAttribute>()?.Template);
        Assert.Contains("profile", routes);
        Assert.Contains("history", routes);
        Assert.Contains("offers", routes);
        Assert.Equal(3, routes.Count);
    }

    [Fact]
    public void DesktopSalesController_ShouldProxySalesOperationsThroughLoyaltyServer()
    {
        var postRoutes = GetHttpPostRoutes(typeof(DesktopSalesController));
        var getRoutes = GetHttpGetRoutes(typeof(DesktopSalesController));

        Assert.Equal("api/desktop/sales", typeof(DesktopSalesController).GetCustomAttribute<RouteAttribute>()?.Template);
        Assert.Contains("calculate", postRoutes);
        Assert.Contains("confirm", postRoutes);
        Assert.Contains("rollback", postRoutes);
        Assert.Contains("receipts/{receiptId:int}", getRoutes);
    }

    [Fact]
    public void CustomerAuth_ShouldKeepSmsLoginEndpoints()
    {
        var postRoutes = GetHttpPostRoutes(typeof(AuthController));

        Assert.Contains("customers/request-code", postRoutes);
        Assert.Contains("customers/login", postRoutes);
        Assert.Contains("cashiers/login", postRoutes);
    }

    private static IReadOnlyCollection<string?> GetHttpGetRoutes(Type type)
        => type.GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Select(m => m.GetCustomAttribute<HttpGetAttribute>()?.Template)
            .Where(x => x is not null)
            .ToArray();

    private static IReadOnlyCollection<string?> GetHttpPostRoutes(Type type)
        => type.GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Select(m => m.GetCustomAttribute<HttpPostAttribute>()?.Template)
            .Where(x => x is not null)
            .ToArray();
}
