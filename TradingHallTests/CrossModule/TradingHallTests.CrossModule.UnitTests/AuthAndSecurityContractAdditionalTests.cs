using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Security;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class AuthAndSecurityContractAdditionalTests
{
    [Fact]
    public async Task Cashier_login_should_reject_role_outside_cashier_and_manager()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var service = new AuthService(db, new TestTokenService(), new InvalidRoleTradingHallERP(), new Sha256PasswordHasher(), new FakeLoyaltySmsService());

        await Assert.ThrowsAsync<UnauthorizedExceptionEx>(() => service.CashierLoginAsync(new CashierLoginRequest("admin", "pass"), CancellationToken.None));

        Assert.Empty(db.Cashiers);
    }

    [Fact]
    public async Task Cashier_login_should_update_existing_mirror_when_role_or_name_changes()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Cashiers.Add(new Cashier { Id = 7, Login = "manager", Name = "Old", PasswordHash = "old", Role = "Cashier", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var service = new AuthService(db, new TestTokenService(), new ChangingRoleTradingHallERP(), new Sha256PasswordHasher(), new FakeLoyaltySmsService());

        var token = await service.CashierLoginAsync(new CashierLoginRequest("manager", "new-pass"), CancellationToken.None);

        Assert.Equal("Manager", token.Role);
        Assert.Single(db.Cashiers);
        var cashier = db.Cashiers.Single();
        Assert.Equal("Manager", cashier.Role);
        Assert.Equal("Manager Name", cashier.Name);
        Assert.NotEqual("old", cashier.PasswordHash);
    }

    [Fact]
    public async Task Customer_login_should_reject_used_sms_challenge()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", CreatedAt = DateTime.UtcNow });
        db.SmsChallenges.Add(new SmsChallenge
        {
            Id = Guid.NewGuid(),
            Phone = "+79990001122",
            Purpose = "customer-login",
            Code = "123456",
            IsUsed = true,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        var service = new AuthService(db, new TestTokenService(), new ChangingRoleTradingHallERP(), new Sha256PasswordHasher(), new FakeLoyaltySmsService());

        await Assert.ThrowsAsync<UnauthorizedExceptionEx>(() => service.CustomerLoginByCodeAsync(new ConfirmCustomerLoginRequest("+79990001122", "123456"), CancellationToken.None));
    }

    [Fact]
    public async Task Customer_login_should_reject_expired_sms_challenge()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", CreatedAt = DateTime.UtcNow });
        db.SmsChallenges.Add(new SmsChallenge
        {
            Id = Guid.NewGuid(),
            Phone = "+79990001122",
            Purpose = "customer-login",
            Code = "123456",
            ExpiresAt = DateTime.UtcNow.AddMinutes(-1),
            CreatedAt = DateTime.UtcNow.AddMinutes(-10)
        });
        await db.SaveChangesAsync();
        var service = new AuthService(db, new TestTokenService(), new ChangingRoleTradingHallERP(), new Sha256PasswordHasher(), new FakeLoyaltySmsService());

        await Assert.ThrowsAsync<UnauthorizedExceptionEx>(() => service.CustomerLoginByCodeAsync(new ConfirmCustomerLoginRequest("+79990001122", "123456"), CancellationToken.None));
    }

    [Fact]
    public async Task Request_customer_login_should_not_create_challenge_for_unknown_customer()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var service = new AuthService(db, new TestTokenService(), new ChangingRoleTradingHallERP(), new Sha256PasswordHasher(), new FakeLoyaltySmsService());

        await Assert.ThrowsAsync<NotFoundException>(() => service.RequestCustomerLoginCodeAsync(new CustomerLoginRequest("+79990001122"), CancellationToken.None));

        Assert.Empty(db.SmsChallenges);
    }

    private sealed class InvalidRoleTradingHallERP : ITradingHallErpClient
    {
        public Task<LoyaltyServer.Application.Models.EnsureWorkstationResponse> AttachWorkstationAsync(string workstationCode, string machineName, CancellationToken cancellationToken)
        => Task.FromResult(new LoyaltyServer.Application.Models.EnsureWorkstationResponse(workstationCode, $"desktop.receipts.{workstationCode}", true));
        public Task<CashierMirrorDto> CashierLoginAsync(string login, string password, CancellationToken cancellationToken) => Task.FromResult(new CashierMirrorDto(99, "Admin", "Admin"));
        public Task<bool> PingAsync(CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class ChangingRoleTradingHallERP : ITradingHallErpClient
    {
        public Task<LoyaltyServer.Application.Models.EnsureWorkstationResponse> AttachWorkstationAsync(string workstationCode, string machineName, CancellationToken cancellationToken)
        => Task.FromResult(new LoyaltyServer.Application.Models.EnsureWorkstationResponse(workstationCode, $"desktop.receipts.{workstationCode}", true));
        public Task<CashierMirrorDto> CashierLoginAsync(string login, string password, CancellationToken cancellationToken) => Task.FromResult(new CashierMirrorDto(7, "Manager Name", "Manager"));
        public Task<bool> PingAsync(CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class TestTokenService : ITokenService
    {
        public TokenResponse CreateToken(Dictionary<string, string> claims, string role) => new("token", DateTime.UtcNow.AddHours(1), role);
    }
}
