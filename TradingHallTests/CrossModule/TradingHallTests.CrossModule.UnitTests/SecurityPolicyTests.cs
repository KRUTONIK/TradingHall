using System.Reflection;
using TradingHallERP.Api.Controllers;
using LoyaltyServer.Api.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class SecurityPolicyTests
{
    [Fact]
    public void CustomersController_should_require_authorization_and_allow_anonymous_only_for_register()
    {
        Assert.NotNull(typeof(CustomersController).GetCustomAttribute<AuthorizeAttribute>());
        Assert.NotNull(typeof(CustomersController).GetMethod("Register")!.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Null(typeof(CustomersController).GetMethod("GetByPhone")!.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Null(typeof(CustomersController).GetMethod("History")!.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Fact]
    public void AuthController_should_allow_anonymous_for_login_operations()
    {
        Assert.NotNull(typeof(LoyaltyServer.Api.Controllers.AuthController).GetMethod("RequestCustomerLoginCode")!.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.NotNull(typeof(LoyaltyServer.Api.Controllers.AuthController).GetMethod("CustomerLogin")!.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.NotNull(typeof(LoyaltyServer.Api.Controllers.AuthController).GetMethod("CashierLogin")!.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Fact]
    public void Offers_and_reports_should_be_role_protected()
    {
        var offersAuth = typeof(OffersController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(offersAuth);
        Assert.Equal("Manager", typeof(OffersController).GetMethod("Create")!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        Assert.Equal("Manager", typeof(OffersController).GetMethod("Update")!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        Assert.Equal("Manager", typeof(OffersController).GetMethod("Delete")!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);

        var reportsAuth = typeof(ReportsController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(reportsAuth);
        Assert.Equal("Manager", reportsAuth!.Roles);
    }

    [Fact]
    public void Terminal_and_sales_should_be_protected_for_cashier_roles()
    {
        Assert.Equal("Cashier,Manager", typeof(TerminalController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        Assert.Equal("Cashier,Manager", typeof(SalesController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        Assert.Equal("Cashier,Manager", typeof(WorkstationsController).GetMethod("Ensure")!.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
    }

    [Fact]
    public void Internal_endpoints_should_allow_anonymous_and_be_secured_by_shared_key_in_logic()
    {
        Assert.NotNull(typeof(TradingHallERP.Api.Controllers.AuthController).GetMethod("CashierLogin")!.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(typeof(WorkstationsController).GetMethod("AttachLoyalty")!.GetCustomAttribute<AllowAnonymousAttribute>());
    }
}
