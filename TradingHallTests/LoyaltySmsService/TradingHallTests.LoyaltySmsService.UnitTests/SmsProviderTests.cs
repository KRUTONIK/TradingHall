using System.Text.Json;
using LoyaltySmsService.Abstractions;
using LoyaltySmsService.TextBee;
using Xunit;

namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class SmsProviderTests
{
    [Fact]
    public async Task TextBee_should_fail_when_api_key_is_missing()
    {
        var provider = new TextBeeSmsProvider(new HttpClient(new FailingHandler()), apiKey: string.Empty, deviceId: "device-id");

        var result = await provider.SendAsync(new SmsProviderMessage("+7999", "code", "1234"), CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("TextBee", result.Provider);
        Assert.Contains("API key", result.ErrorMessage);
    }

    [Fact]
    public async Task TextBee_should_fail_when_device_id_is_missing()
    {
        var provider = new TextBeeSmsProvider(new HttpClient(new FailingHandler()), apiKey: "api-key", deviceId: string.Empty);

        var result = await provider.SendAsync(new SmsProviderMessage("+7999", "code", "1234"), CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("TextBee", result.Provider);
        Assert.Contains("Device ID", result.ErrorMessage);
    }

    [Fact]
    public async Task TextBee_should_parse_successful_response()
    {
        const string responseJson = """
        {
          "data": {
            "success": true,
            "message": "SMS added to queue for processing",
            "smsBatchId": "batch-1",
            "recipientCount": 1
          }
        }
        """;

        var provider = new TextBeeSmsProvider(
            new HttpClient(new JsonHandler(responseJson)),
            apiKey: "test-api-key",
            deviceId: "device-1");

        var result = await provider.SendAsync(new SmsProviderMessage("+79990001122", "code", "1234"), CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal("TextBee", result.Provider);
        Assert.Equal("batch-1", result.ProviderMessageId);
    }

    [Fact]
    public async Task TextBee_should_load_own_settings_file()
    {
        const string responseJson = """
        {
          "data": {
            "success": true,
            "smsBatchId": "batch-from-settings",
            "recipientCount": 1
          }
        }
        """;

        var fileName = Path.Combine(Path.GetTempPath(), $"textbee-{Guid.NewGuid():N}.appsettings.json");
        await File.WriteAllTextAsync(fileName, """
        {
          "ApiKey": "test-api-key",
          "DeviceId": "device-from-file",
          "BaseUrl": "https://api.textbee.dev",
          "SimSubscriptionId": 2
        }
        """);

        try
        {
            var handler = new JsonHandler(responseJson);
            var provider = TextBeeSmsProvider.FromSettingsFile(new HttpClient(handler), fileName);

            var result = await provider.SendAsync(new SmsProviderMessage("8 (999) 000-11-22", "code", "1234"), CancellationToken.None);

            Assert.True(result.Success);
            Assert.Equal("https://api.textbee.dev/api/v1/gateway/devices/device-from-file/send-sms", handler.LastRequestUri!.ToString());
            Assert.True(handler.LastRequestHeaders.TryGetValue("x-api-key", out var apiKeyValues));
            Assert.Contains("test-api-key", apiKeyValues);

            using var body = JsonDocument.Parse(handler.LastRequestBody!);
            Assert.Equal("+79990001122", body.RootElement.GetProperty("recipients")[0].GetString());
            Assert.Equal(2, body.RootElement.GetProperty("simSubscriptionId").GetInt32());
        }
        finally
        {
            File.Delete(fileName);
        }
    }
}
