using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Xunit;
using LoyaltyServer.Infrastructure.Concurrency;

namespace TradingHallTests.CrossModule.IntegrationTests;

public sealed class CustomerAuthFlowIntegrationTests
{
    private static AuthService CreateAuthService(LoyaltyServer.Infrastructure.Persistence.LoyaltyDbContext db, FakeLoyaltySmsService sms)
    {
        var tokenService = new JwtTokenService(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "test",
            ["Jwt:Audience"] = "test-audience",
            ["Jwt:SigningKey"] = "SuperSecretSigningKey_ForTradingHall_2026"
        }).Build());

        return new AuthService(db, tokenService, new FakeTradingHallERP(), new Sha256PasswordHasher(), sms);
    }

    [Fact]
    public async Task Register_request_code_login_and_change_phone_should_work()
    {
        await using var db = TestContexts.CreateLoyaltyDb(Guid.NewGuid().ToString());
        var sms = new FakeLoyaltySmsService();
        var customerService = new CustomerService(db, sms, new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        var authService = CreateAuthService(db, sms);

        var registered = await customerService.RegisterAsync(new CustomerRegisterRequest("+79991112233", "Мария"), CancellationToken.None);
        Assert.Equal("+79991112233", registered.Phone);

        await authService.RequestCustomerLoginCodeAsync(new CustomerLoginRequest("+79991112233"), CancellationToken.None);
        var loginCode = sms.Codes.Last().Code;

        var token = await authService.CustomerLoginByCodeAsync(new ConfirmCustomerLoginRequest("+79991112233", loginCode), CancellationToken.None);
        Assert.Equal("Client", token.Role);
        Assert.False(string.IsNullOrWhiteSpace(token.AccessToken));

        await customerService.RequestPhoneChangeAsync(new RequestPhoneChangeRequest("+79991112233", "Мария", "+79994445566"), CancellationToken.None);
        var changeCode = sms.Codes.Last().Code;

        var changed = await customerService.ConfirmPhoneChangeAsync(
            new ConfirmPhoneChangeRequest("+79991112233", "Мария", "+79994445566", changeCode),
            CancellationToken.None);

        Assert.Equal("+79994445566", changed.Phone);
    }

    [Fact]
    public async Task Login_with_invalid_code_should_fail()
    {
        await using var db = TestContexts.CreateLoyaltyDb(Guid.NewGuid().ToString());
        var sms = new FakeLoyaltySmsService();
        var customerService = new CustomerService(db, sms, new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        var authService = CreateAuthService(db, sms);

        await customerService.RegisterAsync(new CustomerRegisterRequest("+79991112234", "Мария"), CancellationToken.None);
        await authService.RequestCustomerLoginCodeAsync(new CustomerLoginRequest("+79991112234"), CancellationToken.None);

        await Assert.ThrowsAsync<UnauthorizedExceptionEx>(() =>
            authService.CustomerLoginByCodeAsync(new ConfirmCustomerLoginRequest("+79991112234", "000000"), CancellationToken.None));
    }

    [Fact]
    public async Task Change_phone_to_taken_number_should_fail()
    {
        await using var db = TestContexts.CreateLoyaltyDb(Guid.NewGuid().ToString());
        var sms = new FakeLoyaltySmsService();
        var customerService = new CustomerService(db, sms, new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        await customerService.RegisterAsync(new CustomerRegisterRequest("+79991112235", "Мария"), CancellationToken.None);
        await customerService.RegisterAsync(new CustomerRegisterRequest("+79991112236", "Иван"), CancellationToken.None);

        await Assert.ThrowsAsync<ConflictException>(() =>
            customerService.RequestPhoneChangeAsync(new RequestPhoneChangeRequest("+79991112235", "Мария", "+79991112236"), CancellationToken.None));
    }
}
