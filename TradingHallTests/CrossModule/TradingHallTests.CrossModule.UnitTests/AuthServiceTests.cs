using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class AuthServiceTests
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
    public async Task RequestCustomerLoginCode_should_create_challenge_and_send_sms_code()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990000100", Name = "Покупатель", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var sms = new FakeLoyaltySmsService();
        var service = CreateService(db, sms);

        var result = await service.RequestCustomerLoginCodeAsync(new CustomerLoginRequest("+79990000100"), CancellationToken.None);

        Assert.Single(sms.SentCodes);
        Assert.Equal("customer-login", sms.SentCodes.Single().Purpose);
        Assert.Single(db.SmsChallenges);
        Assert.Contains(db.AuditLogs, x => x.Action == "LoginCodeRequested");
    }

    [Fact]
    public async Task CustomerLoginByCode_should_mark_challenge_used_and_return_token()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990000101", Name = "Покупатель", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var sms = new FakeLoyaltySmsService();
        var service = CreateService(db, sms);

        await service.RequestCustomerLoginCodeAsync(new CustomerLoginRequest("+79990000101"), CancellationToken.None);
        var code = sms.SentCodes.Single().Code;

        var token = await service.CustomerLoginByCodeAsync(new ConfirmCustomerLoginRequest("+79990000101", code), CancellationToken.None);
        var challenge = db.SmsChallenges.Single();

        Assert.Equal("Client", token.Role);
        Assert.True(challenge.IsUsed);
        Assert.NotNull(challenge.ConfirmedAt);
        Assert.Contains(db.AuditLogs, x => x.Action == "LoginSucceeded");
    }

    [Fact]
    public async Task CustomerLoginByCode_should_throw_for_invalid_code()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990000102", Name = "Покупатель", CreatedAt = DateTime.UtcNow });
        db.SmsChallenges.Add(new SmsChallenge
        {
            Id = Guid.NewGuid(),
            Phone = "+79990000102",
            Purpose = "customer-login",
            Code = "123456",
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = CreateService(db, new FakeLoyaltySmsService());

        await Assert.ThrowsAsync<UnauthorizedExceptionEx>(() =>
            service.CustomerLoginByCodeAsync(new ConfirmCustomerLoginRequest("+79990000102", "000000"), CancellationToken.None));
    }

    [Fact]
    public async Task CashierLogin_should_create_local_cashier_mirror_and_return_token()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var sms = new FakeLoyaltySmsService();
        var service = CreateService(db, sms);

        var result = await service.CashierLoginAsync(new CashierLoginRequest("cashier", "cashier123"), CancellationToken.None);

        Assert.Equal("Cashier", result.Role);
        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));
        Assert.Single(db.Cashiers);
        Assert.Equal("cashier", db.Cashiers.Single().Login);
    }
}
