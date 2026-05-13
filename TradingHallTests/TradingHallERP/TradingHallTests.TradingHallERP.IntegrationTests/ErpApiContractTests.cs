using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using TradingHallERP.Api.Controllers;
using Xunit;

namespace TradingHallTests.TradingHallERPTests.IntegrationTests;

public sealed class ErpApiContractTests
{
    [Fact]
    public void SalesController_ShouldExposeCashDeskSubmitEndpoint()
    {
        var controllerRoute = typeof(SalesController).GetCustomAttribute<RouteAttribute>()?.Template;
        var method = typeof(SalesController).GetMethod(nameof(SalesController.SubmitCashDeskReceipt));
        var route = method?.GetCustomAttribute<HttpPostAttribute>()?.Template;

        Assert.Equal("api/sales", controllerRoute);
        Assert.Equal("cashdesk/submit", route);
    }

    [Fact]
    public void AuthController_ShouldExposePublicAndInternalCashierLogin()
    {
        var methods = typeof(AuthController).GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(m => m.GetCustomAttribute<HttpPostAttribute>() is not null)
            .Select(m => m.GetCustomAttribute<HttpPostAttribute>()!.Template)
            .ToArray();

        Assert.Contains("/api/auth/cashier-login", methods);
        Assert.Contains("cashier-login", methods);
    }

    [Fact]
    public void WorkstationController_ShouldKeepEnsureAndAttachLoyaltyRoutes()
    {
        var routes = typeof(WorkstationsController).GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Select(m => m.GetCustomAttribute<HttpPostAttribute>()?.Template)
            .Where(x => x is not null)
            .ToArray();

        Assert.Contains("ensure", routes);
        Assert.Contains("attach-loyalty", routes);
    }

    [Fact]
    public void GiftCertificatesController_ShouldExposeValidationEndpoint()
    {
        var controllerRoute = typeof(GiftCertificatesController).GetCustomAttribute<RouteAttribute>()?.Template;
        var method = typeof(GiftCertificatesController).GetMethod(nameof(GiftCertificatesController.Validate));
        var route = method?.GetCustomAttribute<HttpPostAttribute>()?.Template;

        Assert.Equal("api/gift-certificates", controllerRoute);
        Assert.Equal("validate", route);
    }
}
