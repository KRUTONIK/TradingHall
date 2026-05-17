using System.Net;
using System.Text.Json;
using LoyaltySmsService.Abstractions;
using LoyaltySmsService.Api.Models;
using LoyaltySmsService.Api.Services;
using LoyaltySmsService.TextBee;
using Xunit;

namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class LoyaltySmsAdditionalBehaviorTests
{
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
