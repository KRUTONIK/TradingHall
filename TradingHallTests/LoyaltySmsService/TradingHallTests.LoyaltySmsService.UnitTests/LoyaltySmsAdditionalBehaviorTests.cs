using System.Net;
using LoyaltySmsService.Abstractions;
using LoyaltySmsService.Api.Models;
using LoyaltySmsService.Api.Services;
using LoyaltySmsService.Api.Storage;
using LoyaltySmsService.InMemoryDebug;
using LoyaltySmsService.SmsRu;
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
    public async Task SmsRu_should_send_normalized_phone_text_sender_and_test_flag_in_form_body()
    {
        const string responseJson = """
        {
          "status": "OK",
          "status_code": 100,
          "sms": {
            "79990001125": {
              "status": "OK",
              "status_code": 100,
              "sms_id": "sms-1"
            }
          }
        }
        """;
        var handler = new JsonHandler(responseJson);
        var provider = new SmsRuSmsProvider(new HttpClient(handler), "api-key", testMode: true, sender: "TradingHall");

        var result = await provider.SendAsync(new SmsProviderMessage("+7 (999) 000-11-25", "code", "Код 123"), CancellationToken.None);

        Assert.True(result.Success);
        Assert.Contains("to=79990001125", handler.LastRequestBody);
        Assert.Contains("msg=%D0%9A%D0%BE%D0%B4+123", handler.LastRequestBody);
        Assert.Contains("from=TradingHall", handler.LastRequestBody);
        Assert.Contains("test=1", handler.LastRequestBody);
    }

    [Fact]
    public async Task SmsRu_should_return_failure_for_http_error_body()
    {
        var provider = new SmsRuSmsProvider(new HttpClient(new StatusCodeHandler(HttpStatusCode.BadGateway, "bad gateway")), "api-key");

        var result = await provider.SendAsync(new SmsProviderMessage("+79990001126", "code", "Код"), CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("SmsRu", result.Provider);
        Assert.Contains("502", result.ErrorMessage);
        Assert.Contains("bad gateway", result.ErrorMessage);
    }

    [Fact]
    public async Task SmsRu_should_return_failure_when_sms_ru_reports_message_level_error()
    {
        const string responseJson = """
        {
          "status": "OK",
          "status_code": 100,
          "sms": {
            "79990001127": {
              "status": "ERROR",
              "status_code": 207,
              "status_text": "На этот номер нельзя отправить сообщение"
            }
          }
        }
        """;
        var provider = new SmsRuSmsProvider(new HttpClient(new JsonHandler(responseJson)), "api-key");

        var result = await provider.SendAsync(new SmsProviderMessage("+79990001127", "code", "Код"), CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("нельзя", result.ErrorMessage);
    }

    [Fact]
    public async Task SmsRu_should_fallback_to_first_sms_entry_when_normalized_phone_is_absent()
    {
        const string responseJson = """
        {
          "status": "OK",
          "status_code": 100,
          "sms": {
            "000": {
              "status": "OK",
              "status_code": 100,
              "sms_id": "fallback-id"
            }
          }
        }
        """;
        var provider = new SmsRuSmsProvider(new HttpClient(new JsonHandler(responseJson)), "api-key");

        var result = await provider.SendAsync(new SmsProviderMessage("+79990001128", "code", "Код"), CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal("fallback-id", result.ProviderMessageId);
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
