using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class AuthServiceEdgeTests
{
    private static AuthService CreateService(LoyaltyServer.Infrastructure.Persistence.LoyaltyDbContext db, FakeLoyaltySmsService sms)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "test",
            ["Jwt:Audience"] = "test-audience",
            ["Jwt:SigningKey"] = "SuperSecretSigningKey_ForTradingHall_2026"
        }).Build();

        return new AuthService(db, new JwtTokenService(config), new FakeTradingHallERP(), new Sha256PasswordHasher(), sms);
    }

    [Fact]
    public async Task CustomerLoginByCode_should_use_latest_unused_sms_challenge()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990002001", Name = "Покупатель", CreatedAt = DateTime.UtcNow });
        db.SmsChallenges.AddRange(
            new SmsChallenge
            {
                Id = Guid.NewGuid(),
                Phone = "+79990002001",
                Purpose = "customer-login",
                Code = "111111",
                ExpiresAt = DateTime.UtcNow.AddMinutes(5),
                CreatedAt = DateTime.UtcNow.AddMinutes(-5)
            },
            new SmsChallenge
            {
                Id = Guid.NewGuid(),
                Phone = "+79990002001",
                Purpose = "customer-login",
                Code = "222222",
                ExpiresAt = DateTime.UtcNow.AddMinutes(5),
                CreatedAt = DateTime.UtcNow
            });
        await db.SaveChangesAsync();

        var service = CreateService(db, new FakeLoyaltySmsService());

        var token = await service.CustomerLoginByCodeAsync(new ConfirmCustomerLoginRequest("+79990002001", "222222"), CancellationToken.None);

        Assert.Equal("Client", token.Role);
        Assert.Contains(db.SmsChallenges, x => x.Code == "222222" && x.IsUsed);
        Assert.DoesNotContain(db.SmsChallenges, x => x.Code == "111111" && x.IsUsed);
    }

    [Fact]
    public async Task CustomerLoginByCode_should_fail_when_latest_challenge_is_expired()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 2, Phone = "+79990002002", Name = "Покупатель", CreatedAt = DateTime.UtcNow });
        db.SmsChallenges.AddRange(
            new SmsChallenge
            {
                Id = Guid.NewGuid(),
                Phone = "+79990002002",
                Purpose = "customer-login",
                Code = "111111",
                ExpiresAt = DateTime.UtcNow.AddMinutes(5),
                CreatedAt = DateTime.UtcNow.AddMinutes(-10)
            },
            new SmsChallenge
            {
                Id = Guid.NewGuid(),
                Phone = "+79990002002",
                Purpose = "customer-login",
                Code = "222222",
                ExpiresAt = DateTime.UtcNow.AddMinutes(-1),
                CreatedAt = DateTime.UtcNow
            });
        await db.SaveChangesAsync();

        var service = CreateService(db, new FakeLoyaltySmsService());

        await Assert.ThrowsAsync<UnauthorizedExceptionEx>(() =>
            service.CustomerLoginByCodeAsync(new ConfirmCustomerLoginRequest("+79990002002", "222222"), CancellationToken.None));
    }

    [Fact]
    public async Task CashierLogin_should_not_duplicate_existing_cashier_mirror()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Cashiers.Add(new Cashier
        {
            Id = 1,
            Login = "manager",
            Name = "Manager",
            Role = "Manager",
            PasswordHash = "existing-hash",
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = CreateService(db, new FakeLoyaltySmsService());

        var result = await service.CashierLoginAsync(new CashierLoginRequest("manager", "manager123"), CancellationToken.None);

        Assert.Equal("Manager", result.Role);
        Assert.Single(db.Cashiers);
    }
}
