using System.Net;
using System.Net.Http.Json;
using CashDeskServer.Api.Models.Auth;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Helpers;

internal static class AuthTestHelper
{
    public static async Task<CashierLoginResponse> LoginCashierAsync(HttpClient client, string? workstationCode = null)
    {
        EnsureWorkstationHeaders(client, workstationCode);

        var response = await client.PostAsJsonAsync(
            "/api/auth/login-cashier",
            TestDataFactory.CreateLoginRequest());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<CashierLoginResponse>(response);
    }

    public static async Task<CashierLoginResponse> LoginManagerAsync(HttpClient client, string? workstationCode = null)
    {
        EnsureWorkstationHeaders(client, workstationCode);

        var response = await client.PostAsJsonAsync(
            "/api/auth/login-cashier",
            TestDataFactory.CreateManagerLoginRequest());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<CashierLoginResponse>(response);
    }

    internal static void EnsureWorkstationHeaders(HttpClient client, string? workstationCode = null, string machineName = "TEST-PC")
    {
        var code = string.IsNullOrWhiteSpace(workstationCode)
            ? TestDataFactory.WorkstationCode
            : workstationCode.Trim();

        client.DefaultRequestHeaders.Remove("X-Workstation-Code");
        client.DefaultRequestHeaders.Remove("X-Machine-Name");
        client.DefaultRequestHeaders.Add("X-Workstation-Code", code);
        client.DefaultRequestHeaders.Add("X-Machine-Name", machineName);
    }
}
