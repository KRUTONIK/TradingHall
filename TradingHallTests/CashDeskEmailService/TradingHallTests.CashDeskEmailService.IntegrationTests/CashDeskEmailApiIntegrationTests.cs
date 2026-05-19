using System.Net;
using System.Net.Http.Json;
using CashDeskEmailService.Api.Models;
using CashDeskEmailService.Api.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace TradingHallTests.CashDeskEmailServiceTests.IntegrationTests;

public sealed class CashDeskEmailApiIntegrationTests
{
    [Fact]
    public async Task HealthEndpoints_ShouldReturnOk()
    {
        await using var factory = new EmailServiceTestFactory();
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
    }

    [Fact]
    public async Task SentReceipt_ShouldBeStoredAndReturnedByMessageId()
    {
        await using var factory = new EmailServiceTestFactory();
        using var client = factory.CreateClient();

        var sentResponse = await client.PostAsJsonAsync("/api/email-receipts/send", CreateRequest());
        var sent = await sentResponse.Content.ReadFromJsonAsync<SendReceiptEmailResponse>();
        var stored = await client.GetFromJsonAsync<EmailReceiptMessage>($"/api/email-receipts/{sent!.MessageId}");
        var all = await client.GetFromJsonAsync<EmailReceiptMessage[]>("/api/email-receipts");

        Assert.Equal(HttpStatusCode.OK, sentResponse.StatusCode);
        Assert.Equal("Sent", sent.Status);
        Assert.Equal(sent.AttachmentName, stored!.AttachmentName);
        Assert.Contains(all!, x => x.MessageId == sent.MessageId);
        Assert.NotNull(factory.Sender.LastMessage);
    }

    private static SendReceiptEmailRequest CreateRequest() => new()
    {
        CustomerEmail = "buyer@test.ru",
        DocumentType = EmailDocumentTypes.Receipt,
        Receipt = new ReceiptEmailModel
        {
            LocalReceiptId = "local-1",
            ErpReceiptId = 100,
            CreatedAt = DateTime.UtcNow,
            CashierName = "Тестовый кассир",
            WorkstationCode = "WS-TEST-01",
            InitialAmount = 100m,
            DiscountAmount = 0m,
            TotalAmount = 100m,
            PaidAmount = 100m,
            Items =
            [
                new ReceiptEmailItem("Молоко", "4600000000010", 1, 1m, 100m, 100m)
            ]
        }
    };

    private sealed class EmailServiceTestFactory : WebApplicationFactory<Program>
    {
        public CapturingEmailSender Sender { get; } = new();

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(Sender);
            });
        }
    }

    public sealed class CapturingEmailSender : IEmailSender
    {
        public EmailMessage? LastMessage { get; private set; }

        public Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            LastMessage = message;
            return Task.FromResult(new EmailSendResult(true));
        }
    }
}
