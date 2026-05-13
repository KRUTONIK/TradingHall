using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public interface IAuthApiClient
{
    Task<CashierLoginResultModel> LoginCashierAsync(string login, string password, CancellationToken cancellationToken);
}
