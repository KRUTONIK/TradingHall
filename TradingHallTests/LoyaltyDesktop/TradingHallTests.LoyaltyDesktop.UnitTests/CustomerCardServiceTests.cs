using Xunit;
using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class CustomerCardServiceTests
{
    [Fact]
    public async Task Register_should_create_customer()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("t", DateTime.UtcNow.AddHours(1), "Cashier", "cashier"));
        var api = new FakeCustomersApiClient();
        var service = new CustomerCardService(api, new FakeOffersApiClient(), session, new InputValidator());

        var customer = await service.RegisterAsync("+79990009999", "Пётр", CancellationToken.None);

        Assert.Equal("+79990009999", customer.Phone);
        Assert.Equal("Пётр", customer.Name);
    }

    [Fact]
    public async Task Request_and_confirm_recovery_should_change_phone()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("t", DateTime.UtcNow.AddHours(1), "Manager", "manager"));
        var api = new FakeCustomersApiClient();
        var service = new CustomerCardService(api, new FakeOffersApiClient(), session, new InputValidator());

        var message = await service.RequestRecoveryAsync("+79990001122", "Иван Иванов", "+79995550000", CancellationToken.None);
        var customer = await service.ConfirmRecoveryAsync("+79990001122", "Иван Иванов", "+79995550000", "123456", CancellationToken.None);

        Assert.Equal("+79995550000", message.Target);
        Assert.Equal("+79995550000", customer.Phone);
    }
}
