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
        var debugGroups = await client.GetFromJsonAsync<DebugSmsGroup[]>("/debug/sms/json");
        var debugPage = await client.GetStringAsync("/debug/sms");

        Assert.Equal(HttpStatusCode.OK, code.StatusCode);
        Assert.Equal(HttpStatusCode.OK, text.StatusCode);
        Assert.NotNull(history);
        Assert.Contains(history!, x => x.Code == "123456" && x.Provider == "InMemoryDebug" && x.Status == "sent");
        Assert.Contains(history!, x => x.Type == "offer" && x.Provider == "InMemoryDebug" && x.Status == "sent");
        Assert.NotNull(debugGroups);
        var phoneGroup = Assert.Single(debugGroups!, x => x.Phone == "+79990001122");
        Assert.Contains(phoneGroup.Types, x => x.Type == "code" && x.Title == "Коды" && x.Messages.Count() == 1);
        Assert.Contains(phoneGroup.Types, x => x.Type == "offer" && x.Title == "Предложения" && x.Messages.Count() == 1);
        Assert.Contains("+79990001122", debugPage);
        Assert.Contains("Коды", debugPage);
        Assert.Contains("Предложения", debugPage);

        var clear = await client.DeleteAsync("/api/messages/history");
        var empty = await client.GetFromJsonAsync<SmsHistoryItem[]>("/api/messages/history");
        var debugClear = await client.DeleteAsync("/debug/sms");
        var emptyDebug = await client.GetFromJsonAsync<DebugSmsGroup[]>("/debug/sms/json");

        Assert.Equal(HttpStatusCode.OK, clear.StatusCode);
        Assert.Empty(empty!);
        Assert.Equal(HttpStatusCode.OK, debugClear.StatusCode);
        Assert.Empty(emptyDebug!);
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