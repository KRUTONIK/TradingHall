using System.Collections.Concurrent;
using System.Security.Claims;
using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Models;
using TradingHallERP.Infrastructure.Persistence;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using LoyaltyTradingHallERP = LoyaltyServer.Application.Abstractions.ITradingHallErpClient;
using LoyaltyMessagePublisher = LoyaltyServer.Application.Abstractions.IMessagePublisher;
using LoyaltyLoyaltySmsService = LoyaltyServer.Application.Abstractions.ILoyaltySmsService;

namespace TradingHallTests.CrossModule.UnitTests;

public static class UnitTestContexts
{
    public static LoyaltyDbContext CreateLoyaltyDb(string? name = null)
    {
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<LoyaltyDbContext>()
            .UseInMemoryDatabase(name ?? Guid.NewGuid().ToString())
            .Options;

        return new LoyaltyDbContext(options);
    }

    public static ErpDbContext CreateErpDb(string? name = null)
    {
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<ErpDbContext>()
            .UseInMemoryDatabase(name ?? Guid.NewGuid().ToString())
            .Options;

        return new ErpDbContext(options);
    }

    public static ClaimsPrincipal CreateCashierPrincipal(int cashierId = 1, string role = "Cashier", string login = "cashier")
    {
        var identity = new ClaimsIdentity(new[]
        {
            new Claim("cashier_id", cashierId.ToString()),
            new Claim("login", login),
            new Claim(ClaimTypes.Role, role),
            new Claim("role", role)
        }, "Test");

        return new ClaimsPrincipal(identity);
    }

    public static ClaimsPrincipal CreateAnonymousPrincipal() => new(new ClaimsIdentity());
}
