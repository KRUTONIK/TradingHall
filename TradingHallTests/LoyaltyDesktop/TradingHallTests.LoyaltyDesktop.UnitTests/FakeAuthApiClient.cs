using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

internal sealed class FakeAuthApiClient : IAuthApiClient
{
    public Task<CashierLoginResultModel> LoginCashierAsync(string login, string password, CancellationToken cancellationToken)
        => Task.FromResult(new CashierLoginResultModel("desktop-token", DateTime.UtcNow.AddHours(1), login == "manager" ? "Manager" : "Cashier"));
}
