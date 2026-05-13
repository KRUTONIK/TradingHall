
namespace LoyaltyDesktop.Core.Auth.Contracts;

public interface IAuthApiClient
{
    Task<CashierLoginResultModel> LoginCashierAsync(string login, string password, CancellationToken cancellationToken);
}
