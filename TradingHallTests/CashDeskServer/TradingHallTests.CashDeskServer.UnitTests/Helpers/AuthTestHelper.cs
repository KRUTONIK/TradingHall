using System.Net;
using System.Net.Http.Json;
using CashDeskServer.Api.Models.Auth;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Helpers;

internal static class AuthTestHelper
{
    public static async Task<CashierLoginResponse> LoginCashierAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/login-cashier",
            TestDataFactory.CreateLoginRequest());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<CashierLoginResponse>(response);
    }

    public static async Task<CashierLoginResponse> LoginManagerAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/login-cashier",
            TestDataFactory.CreateManagerLoginRequest());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<CashierLoginResponse>(response);
    }
}
