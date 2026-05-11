using System.Net;
using System.Net.Http.Json;
using CashDeskEmailService.Api.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace TradingHallTests.CashDeskEmailServiceTests.IntegrationTests;

public sealed class CashDeskEmailApiIntegrationTests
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
    public async Task SentReceipt_ShouldBeStoredAndReturnedByMessageId()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var sentResponse = await client.PostAsJsonAsync("/api/email-receipts/send", CreateRequest());
        var sent = await sentResponse.Content.ReadFromJsonAsync<SendReceiptEmailResponse>();
        var stored = await client.GetFromJsonAsync<EmailReceiptMessage>($"/api/email-receipts/{sent!.MessageId}");
        var all = await client.GetFromJsonAsync<EmailReceiptMessage[]>("/api/email-receipts");

        Assert.Equal(HttpStatusCode.OK, sentResponse.StatusCode);
        Assert.Equal("Sent", sent.Status);
        Assert.Equal(sent.MessageId, stored!.MessageId);
        Assert.Contains(all!, x => x.MessageId == sent.MessageId);
    }

    private static SendReceiptEmailRequest CreateRequest() => new()
    {
        LocalReceiptId = "local-1",
        ErpReceiptId = 100,
        CustomerEmail = "buyer@test.ru",
        ReceiptText = "КАССОВЫЙ ЧЕК",
        TotalAmount = 100m,
        CreatedAt = DateTime.UtcNow
    };
}
