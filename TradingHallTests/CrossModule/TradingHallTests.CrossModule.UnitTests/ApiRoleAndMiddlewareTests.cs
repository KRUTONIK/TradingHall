using System.Net;
using System.Security.Claims;
using System.Text.Json;
using LoyaltyServer.Api.Controllers;
using LoyaltyServer.Api.Middleware;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Common.Security;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Concurrency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class ApiRoleAndMiddlewareTests
{
    [Fact]
    public void App_roles_should_have_exact_contract_values()
    {
        Assert.Equal("Cashier", AppRoles.Cashier);
        Assert.Equal("Manager", AppRoles.Manager);
        Assert.Equal("Client", AppRoles.Client);
        Assert.Equal("Cashier,Manager", AppRoles.CashierOrManager);
    }

    [Fact]
    public void Api_authorize_attributes_should_not_reference_removed_roles()
    {
        var controllerTypes = typeof(MobileController).Assembly.GetTypes()
            .Concat(typeof(TradingHallERP.Api.Controllers.SalesController).Assembly.GetTypes())
            .Where(x => typeof(ControllerBase).IsAssignableFrom(x))
            .ToList();

        var roles = controllerTypes
            .SelectMany(type => type.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true).Cast<AuthorizeAttribute>()
                .Concat(type.GetMethods().SelectMany(method => method.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true).Cast<AuthorizeAttribute>())))
            .Select(attribute => attribute.Roles)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .SelectMany(value => value!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        Assert.Contains(AppRoles.Cashier, roles);
        Assert.Contains(AppRoles.Manager, roles);
        Assert.Contains(AppRoles.Client, roles);
        Assert.False(roles.Contains("Admin", StringComparer.OrdinalIgnoreCase));
        Assert.False(roles.Contains("Administrator", StringComparer.OrdinalIgnoreCase));
        Assert.False(roles.Contains("Customer", StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Mobile_profile_should_use_phone_from_client_token_claim()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", BonusBalance = 42m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var customerService = new CustomerService(db, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        var offerService = new OfferService(db, new FakeLoyaltySmsService());
        var controller = new MobileController(customerService, offerService)
        {
            ControllerContext = CreateControllerContext("+79990001122", AppRoles.Client)
        };

        var result = await controller.Profile(CancellationToken.None);
        var ok = Assert.IsType<OkObjectResult>(result);
        var dto = Assert.IsType<LoyaltyServer.Application.Models.CustomerDto>(ok.Value);
        Assert.Equal("+79990001122", dto.Phone);
        Assert.Equal(42m, dto.BonusBalance);
    }

    [Fact]
    public async Task Mobile_history_and_offers_should_return_only_current_client_data()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.AddRange(
            new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", BonusBalance = 0m, CreatedAt = DateTime.UtcNow },
            new Customer { Id = 2, Phone = "+79990002233", Name = "Мария", BonusBalance = 0m, CreatedAt = DateTime.UtcNow });
        db.BonusOperations.Add(new BonusOperation { Id = Guid.NewGuid(), CustomerId = 1, OperationType = "Accrual", Amount = 5m, BalanceBefore = 0m, BalanceAfter = 5m, Source = "Purchase", Description = "Начисление", CreatedAt = DateTime.UtcNow });
        db.Offers.AddRange(
            new Offer { Id = 1, StatusType = "Active", Name = "Общая", StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(1), DiscountType = "Fixed", DiscountValue = 10m, BonusAccrualType = "Fixed", BonusValue = 0m, Applicability = "AllReceipt", CreatedAt = DateTime.UtcNow },
            new Offer { Id = 2, StatusType = "Active", OwnerCustomerId = 1, Name = "Ивану", StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(1), DiscountType = "Fixed", DiscountValue = 10m, BonusAccrualType = "Fixed", BonusValue = 0m, Applicability = "AllReceipt", CreatedAt = DateTime.UtcNow },
            new Offer { Id = 3, StatusType = "Active", OwnerCustomerId = 2, Name = "Марии", StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(1), DiscountType = "Fixed", DiscountValue = 10m, BonusAccrualType = "Fixed", BonusValue = 0m, Applicability = "AllReceipt", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var controller = new MobileController(new CustomerService(db, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry())), new OfferService(db, new FakeLoyaltySmsService()))
        {
            ControllerContext = CreateControllerContext("+79990001122", AppRoles.Client)
        };

        var historyResult = await controller.History(CancellationToken.None);
        var history = Assert.IsAssignableFrom<IReadOnlyCollection<LoyaltyServer.Application.Models.CustomerBonusHistoryItemDto>>(Assert.IsType<OkObjectResult>(historyResult).Value);
        Assert.Single(history);

        var offersResult = await controller.Offers(CancellationToken.None);
        var offers = Assert.IsAssignableFrom<IReadOnlyCollection<LoyaltyServer.Application.Models.OfferDto>>(Assert.IsType<OkObjectResult>(offersResult).Value);
        Assert.Equal(2, offers.Count);
        Assert.DoesNotContain(offers, x => x.Name == "Марии");
    }

    [Fact]
    public async Task Mobile_controller_should_throw_when_token_has_no_phone_claim()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var controller = new MobileController(new CustomerService(db, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry())), new OfferService(db, new FakeLoyaltySmsService()))
        {
            ControllerContext = CreateControllerContext(null, AppRoles.Client)
        };

        await Assert.ThrowsAsync<UnauthorizedExceptionEx>(() => controller.Profile(CancellationToken.None));
    }

    [Fact]
    public async Task Reports_controller_export_should_return_server_generated_csv_file_with_utf8_bom()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var controller = new ReportsController(new ReportsService(db));
        var result = await controller.ExportCustomerActivity(null, null, CancellationToken.None);

        var file = Assert.IsType<FileContentResult>(result);
        Assert.Equal("buyer-activity.csv", file.FileDownloadName);
        Assert.StartsWith("text/csv", file.ContentType);
        Assert.True(file.FileContents.Length > 3);
        Assert.Equal(0xEF, file.FileContents[0]);
        Assert.Equal(0xBB, file.FileContents[1]);
        Assert.Equal(0xBF, file.FileContents[2]);
    }

    [Fact]
    public async Task Exception_middleware_should_return_business_error_json_and_status_code()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/api/test";
        context.Response.Body = new MemoryStream();

        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new ValidationExceptionEx("Некорректный запрос."),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;
        var payload = await JsonSerializer.DeserializeAsync<Dictionary<string, string>>(context.Response.Body);
        Assert.Equal((int)HttpStatusCode.BadRequest, context.Response.StatusCode);
        Assert.Equal("validation_failed", payload!["code"]);
        Assert.Equal("Некорректный запрос.", payload["message"]);
    }

    [Fact]
    public async Task Exception_middleware_should_hide_unhandled_exception_details()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/test";
        context.Response.Body = new MemoryStream();

        var middleware = new ExceptionHandlingMiddleware(
            _ => throw new InvalidOperationException("database password leaked"),
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;
        var payload = await JsonSerializer.DeserializeAsync<Dictionary<string, string>>(context.Response.Body);
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.Equal("internal_error", payload!["code"]);
        Assert.DoesNotContain("database password", payload["message"], StringComparison.OrdinalIgnoreCase);
    }

    private static ControllerContext CreateControllerContext(string? phone, string role)
    {
        var claims = new List<Claim> { new(ClaimTypes.Role, role), new("role", role) };
        if (phone is not null)
        {
            claims.Add(new Claim("phone", phone));
        }

        return new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"))
            }
        };
    }
}
