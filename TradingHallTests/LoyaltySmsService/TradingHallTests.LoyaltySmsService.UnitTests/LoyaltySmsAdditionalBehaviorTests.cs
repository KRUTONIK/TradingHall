using System.Net;
using System.Text.Json;
using LoyaltySmsService.Abstractions;
using LoyaltySmsService.Api.Models;
using LoyaltySmsService.Api.Services;
using LoyaltySmsService.Api.Storage;
using LoyaltySmsService.InMemoryDebug;
using LoyaltySmsService.TextBee;
using Xunit;

namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class LoyaltySmsAdditionalBehaviorTests
{
    [Fact]
    public async Task SendText_should_default_blank_type_to_text_and_trim_all_fields()
    {
        var provider = new RecordingSmsProvider(SmsProviderResult.Sent("fake", "provider-id"));
        var store = new InMemorySmsMessageStore();
        var service = new LoyaltySmsMessageService(provider, store);

        var response = await service.SendTextAsync(
            new SendTextRequest { Phone = "  +79990001122  ", Type = "   ", Text = "  Привет  " },
            CancellationToken.None);

        Assert.Equal("sent", response.Status);
        Assert.Equal("+79990001122", response.Phone);
        Assert.Equal("text", response.Type);
        Assert.Equal("+79990001122", provider.LastMessage!.Phone);
        Assert.Equal("text", provider.LastMessage.Type);
        Assert.Equal("Привет", provider.LastMessage.Text);
        var stored = Assert.Single(await store.GetAllAsync(CancellationToken.None));
        Assert.Null(stored.Code);
        Assert.Equal("Привет", stored.Text);
    }

    [Fact]
    public async Task SendCode_should_trim_purpose_and_code_before_passing_text_to_provider()
    {
        var provider = new RecordingSmsProvider(SmsProviderResult.Sent("fake", "code-id"));
        var service = new LoyaltySmsMessageService(provider, new InMemorySmsMessageStore());

        var response = await service.SendCodeAsync(
            new SendCodeRequest { Phone = " +79990001123 ", Purpose = " login ", Code = " 654321 " },
            CancellationToken.None);

        Assert.Equal("code", response.Type);
        Assert.Equal("+79990001123", response.Phone);
        Assert.Equal("[login] код 654321", provider.LastMessage!.Text);
    }

    [Fact]
    public async Task Message_history_should_return_snapshot_not_mutable_internal_list()
    {
        var store = new InMemorySmsMessageStore();
        await store.AddAsync(new SmsMessage(DateTime.UtcNow, "+1", "text", "one", null, "fake", "sent", "1", null), CancellationToken.None);

        var firstSnapshot = await store.GetAllAsync(CancellationToken.None);
        await store.AddAsync(new SmsMessage(DateTime.UtcNow, "+2", "text", "two", null, "fake", "sent", "2", null), CancellationToken.None);
        var secondSnapshot = await store.GetAllAsync(CancellationToken.None);

        Assert.Single(firstSnapshot);
        Assert.Equal(2, secondSnapshot.Count);
    }

    [Fact]
    public async Task InMemoryDebug_provider_should_trim_message_before_storing()
    {
        var store = new InMemoryDebugSmsStore();
        var provider = new InMemoryDebugSmsProvider(store);

        await provider.SendAsync(new SmsProviderMessage("  +79990001124  ", " offer ", "  Купон 100  "), CancellationToken.None);

        var message = Assert.Single(await store.GetAllAsync(CancellationToken.None));
        Assert.Equal("+79990001124", message.Phone);
        Assert.Equal("offer", message.Type);
        Assert.Equal("Купон 100", message.Text);
    }

    [Fact]
    public async Task TextBee_should_send_e164_phone_text_api_key_and_sim_id_in_json_body()
    {
        const string responseJson = """
        {
          "data": {
            "success": true,
            "smsBatchId": "sms-batch-1",
            "recipientCount": 1
          }
        }
        """;
        var handler = new JsonHandler(responseJson);
        var provider = new TextBeeSmsProvider(
            new HttpClient(handler),
            apiKey: "api-key",
            deviceId: "device-1",
            simSubscriptionId: 1);

        var result = await provider.SendAsync(new SmsProviderMessage("+7 (999) 000-11-25", "code", "Код 123"), CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal("https://api.textbee.dev/api/v1/gateway/devices/device-1/send-sms", handler.LastRequestUri!.ToString());
        Assert.True(handler.LastRequestHeaders.TryGetValue("x-api-key", out var apiKeyValues));
        Assert.Contains("api-key", apiKeyValues);

        using var body = JsonDocument.Parse(handler.LastRequestBody!);
        Assert.Equal("+79990001125", body.RootElement.GetProperty("recipients")[0].GetString());
        Assert.Equal("Код 123", body.RootElement.GetProperty("message").GetString());
        Assert.Equal(1, body.RootElement.GetProperty("simSubscriptionId").GetInt32());
    }

    [Fact]
    public async Task TextBee_should_return_failure_for_http_error_body()
    {
        var provider = new TextBeeSmsProvider(
            new HttpClient(new StatusCodeHandler(HttpStatusCode.BadGateway, "{\"error\":\"bad gateway\"}")),
            apiKey: "api-key",
            deviceId: "device-1");

        var result = await provider.SendAsync(new SmsProviderMessage("+79990001126", "code", "Код"), CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("TextBee", result.Provider);
        Assert.Contains("502", result.ErrorMessage);
        Assert.Contains("bad gateway", result.ErrorMessage);
    }

    [Fact]
    public async Task TextBee_should_return_failure_when_gateway_reports_error()
    {
        const string responseJson = """
        {
          "data": {
            "success": false,
            "error": "Device does not exist or is not enabled"
          }
        }
        """;
        var provider = new TextBeeSmsProvider(
            new HttpClient(new JsonHandler(responseJson)),
            apiKey: "api-key",
            deviceId: "device-1");

        var result = await provider.SendAsync(new SmsProviderMessage("+79990001127", "code", "Код"), CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("Device", result.ErrorMessage);
    }

    [Fact]
    public async Task TextBee_should_parse_firebase_message_id_response()
    {
        const string responseJson = """
        {
          "data": {
            "successCount": 1,
            "failureCount": 0,
            "responses": [
              {
                "success": true,
                "messageId": "firebase-message-id"
              }
            ]
          }
        }
        """;
        var provider = new TextBeeSmsProvider(
            new HttpClient(new JsonHandler(responseJson)),
            apiKey: "api-key",
            deviceId: "device-1");

        var result = await provider.SendAsync(new SmsProviderMessage("8 (999) 000-11-28", "code", "Код"), CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal("firebase-message-id", result.ProviderMessageId);
    }

    private sealed class StatusCodeHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _statusCode;
        private readonly string _body;

        public StatusCodeHandler(HttpStatusCode statusCode, string body)
        {
            _statusCode = statusCode;
            _body = body;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(_statusCode) { Content = new StringContent(_body) });
    }
}
