using LoyaltySmsService.Abstractions;
using LoyaltySmsService.ConsoleDebug;
using LoyaltySmsService.SmsRu;
using Xunit;

namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class SmsProviderTests
{
    [Fact]
    public async Task ConsoleDebug_should_write_message_to_output()
    {
        var writer = new StringWriter();
        var provider = new ConsoleDebugSmsProvider(writer);

        var result = await provider.SendAsync(new SmsProviderMessage("+7999", "code", "1234"), CancellationToken.None);
        var output = writer.ToString();

        Assert.True(result.Success);
        Assert.Equal("ConsoleDebug", result.Provider);
        Assert.StartsWith("console-debug-", result.ProviderMessageId);
        Assert.Contains("Phone: +7999", output);
        Assert.Contains("Type: code", output);
        Assert.Contains("Text: 1234", output);
    }

    [Fact]
    public async Task SmsRu_should_fail_when_api_id_is_missing()
    {
        var provider = new SmsRuSmsProvider(new HttpClient(new FailingHandler()), apiId: string.Empty);

        var result = await provider.SendAsync(new SmsProviderMessage("+7999", "code", "1234"), CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("api_id", result.ErrorMessage);
    }

    [Fact]
    public async Task SmsRu_should_parse_successful_response()
    {
        const string responseJson = """
        {
          "status": "OK",
          "status_code": 100,
          "sms": {
            "79990001122": {
              "status": "OK",
              "status_code": 100,
              "sms_id": "000000-10000000"
            }
          }
        }
        """;

        var provider = new SmsRuSmsProvider(
            new HttpClient(new JsonHandler(responseJson)),
            apiId: "test-api-id",
            testMode: true);

        var result = await provider.SendAsync(new SmsProviderMessage("+79990001122", "code", "1234"), CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal("SmsRu", result.Provider);
        Assert.Equal("000000-10000000", result.ProviderMessageId);
    }

    [Fact]
    public async Task SmsRu_should_load_own_settings_file()
    {
        const string responseJson = """
        {
          "status": "OK",
          "status_code": 100,
          "sms": {
            "79990001122": {
              "status": "OK",
              "status_code": 100,
              "sms_id": "000000-10000000"
            }
          }
        }
        """;

        var fileName = Path.Combine(Path.GetTempPath(), $"smsru-{Guid.NewGuid():N}.appsettings.json");
        await File.WriteAllTextAsync(fileName, """
        {
          "ApiId": "test-api-id",
          "TestMode": true,
          "BaseUrl": "https://sms.ru",
          "Sender": "TradingHall"
        }
        """);

        try
        {
            var handler = new JsonHandler(responseJson);
            var provider = SmsRuSmsProvider.FromSettingsFile(new HttpClient(handler), fileName);

            var result = await provider.SendAsync(new SmsProviderMessage("+79990001122", "code", "1234"), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Contains("api_id=test-api-id", handler.LastRequestBody);
            Assert.Contains("test=1", handler.LastRequestBody);
            Assert.Contains("from=TradingHall", handler.LastRequestBody);
        }
        finally
        {
            File.Delete(fileName);
        }
    }
}
