using LoyaltyDesktop.Core;
using System.Text;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

internal sealed class DesktopAuthApi : IAuthApiClient
{
    public Task<CashierLoginResultModel> LoginCashierAsync(string login, string password, CancellationToken cancellationToken)
        => Task.FromResult(new CashierLoginResultModel("desktop-flow-token", DateTime.UtcNow.AddHours(1), login == "manager" ? "Manager" : "Cashier"));
}
