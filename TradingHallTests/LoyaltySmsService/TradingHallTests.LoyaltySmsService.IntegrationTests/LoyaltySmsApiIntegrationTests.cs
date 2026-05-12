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
    public async Task SendCodeAndText_ShouldBeVisibleInHistoryAndClearable()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var code = await client.PostAsJsonAsync("/api/messages/send-code", new { phone = "+79990001122", purpose = "login", code = "123456" });
        var text = await client.PostAsJsonAsync("/api/messages/send-text", new { phone = "+79990001122", type = "offer", text = "Вам доступен купон" });
        var history = await client.GetFromJsonAsync<SmsHistoryItem[]>("/api/messages/history");

        Assert.Equal(HttpStatusCode.OK, code.StatusCode);
        Assert.Equal(HttpStatusCode.OK, text.StatusCode);
        Assert.NotNull(history);
        Assert.Contains(history!, x => x.Code == "123456" && x.Provider == "ConsoleDebug" && x.Status == "sent");
        Assert.Contains(history!, x => x.Type == "offer" && x.Provider == "ConsoleDebug" && x.Status == "sent");

        var clear = await client.DeleteAsync("/api/messages/history");
        var empty = await client.GetFromJsonAsync<SmsHistoryItem[]>("/api/messages/history");

        Assert.Equal(HttpStatusCode.OK, clear.StatusCode);
        Assert.Empty(empty!);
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