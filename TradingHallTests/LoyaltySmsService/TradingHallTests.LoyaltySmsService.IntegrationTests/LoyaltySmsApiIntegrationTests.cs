using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace TradingHallTests.LoyaltySmsServiceTests.IntegrationTests;

public sealed class LoyaltySmsApiIntegrationTests
{
    [Fact]
    public async Task HealthEndpoints_ShouldReturnOk()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
    }

    [Fact]
    public async Task SendCode_ShouldValidateRequest()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/messages/send-code", new { phone = "", purpose = "login", code = "123456" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}