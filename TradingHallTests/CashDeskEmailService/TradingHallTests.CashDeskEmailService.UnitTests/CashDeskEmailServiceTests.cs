using System.Net;
using System.Net.Http.Json;
using CashDeskEmailService.Api.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace TradingHallTests.CashDeskEmailServiceTests.UnitTests;

public sealed class CashDeskEmailServiceTests
{
    [Fact]
    public async Task SendReceipt_WhenEmailValid_ShouldReturnSent()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/email-receipts/send",
            CreateRequest());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<SendReceiptEmailResponse>();
        Assert.NotNull(result);
        Assert.Equal("Sent", result!.Status);
        Assert.Equal("buyer@test.ru", result.CustomerEmail);
        Assert.False(string.IsNullOrWhiteSpace(result.MessageId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SendReceipt_WhenEmailEmpty_ShouldReturnBadRequest(string email)
    {
        await AssertBadRequestAsync(
            CreateRequest(customerEmail: email),
            "Email покупателя не указан");
    }

    [Fact]
    public async Task SendReceipt_WhenEmailInvalid_ShouldReturnBadRequest()
    {
        await AssertBadRequestAsync(
            CreateRequest(customerEmail: "wrong-email"),
            "Email покупателя указан неверно");
    }

    [Fact]
    public async Task SendReceipt_WhenReceiptTextEmpty_ShouldReturnBadRequest()
    {
        await AssertBadRequestAsync(
            CreateRequest(receiptText: ""),
            "Текст чека не указан");
    }

    [Fact]
    public async Task SendReceipt_WhenTotalAmountZero_ShouldReturnBadRequest()
    {
        await AssertBadRequestAsync(
            CreateRequest(totalAmount: 0m),
            "Сумма чека должна быть больше нуля");
    }

    [Fact]
    public async Task SendReceipt_WhenFakeSenderFails_ShouldReturnFailed()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/email-receipts/send",
            CreateRequest(customerEmail: "fail@test.ru"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<SendReceiptEmailResponse>();
        Assert.NotNull(result);
        Assert.Equal("Failed", result!.Status);
        Assert.Equal("Не получилось отправить письмо через заглушку", result.ErrorMessage);
    }

    [Fact]
    public async Task GetMessage_WhenExists_ShouldReturnMessage()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var sendResponse = await client.PostAsJsonAsync(
            "/api/email-receipts/send",
            CreateRequest());
        var sent = await sendResponse.Content.ReadFromJsonAsync<SendReceiptEmailResponse>();

        var response = await client.GetAsync($"/api/email-receipts/{sent!.MessageId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var message = await response.Content.ReadFromJsonAsync<EmailReceiptMessage>();
        Assert.Equal(sent.MessageId, message!.MessageId);
    }

    [Fact]
    public async Task GetMessage_WhenNotExists_ShouldReturnNotFound()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/email-receipts/missing");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetMessages_WhenMessagesExist_ShouldReturnList()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/email-receipts/send", CreateRequest());

        var response = await client.GetAsync("/api/email-receipts");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var messages = await response.Content.ReadFromJsonAsync<IReadOnlyCollection<EmailReceiptMessage>>();
        Assert.NotNull(messages);
        Assert.NotEmpty(messages!);
    }

    private static async Task AssertBadRequestAsync(SendReceiptEmailRequest request, string expectedError)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/email-receipts/send", request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(expectedError, body);
    }

    private static SendReceiptEmailRequest CreateRequest(
        string customerEmail = "buyer@test.ru",
        string receiptText = "КАССОВЫЙ ЧЕК",
        decimal totalAmount = 100m)
    {
        return new SendReceiptEmailRequest
        {
            LocalReceiptId = "local-1",
            ErpReceiptId = 1001,
            CustomerEmail = customerEmail,
            ReceiptText = receiptText,
            TotalAmount = totalAmount,
            CreatedAt = DateTime.UtcNow
        };
    }
}
