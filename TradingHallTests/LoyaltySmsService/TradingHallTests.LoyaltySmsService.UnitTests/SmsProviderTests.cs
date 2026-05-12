using LoyaltySmsService.Abstractions;
using LoyaltySmsService.InMemoryDebug;
using LoyaltySmsService.SmsRu;
using Xunit;

namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class SmsProviderTests
{
    [Fact]
    public async Task InMemoryDebug_should_store_message_in_memory()
    {
        var store = new InMemoryDebugSmsStore();
        var provider = new InMemoryDebugSmsProvider(store);

        var result = await provider.SendAsync(new SmsProviderMessage("+7999", "code", "1234"), CancellationToken.None);
        var messages = await store.GetAllAsync(CancellationToken.None);
        var message = Assert.Single(messages);

        Assert.True(result.Success);
        Assert.Equal("InMemoryDebug", result.Provider);
        Assert.StartsWith("inmemory-debug-", result.ProviderMessageId);
        Assert.Equal("+7999", message.Phone);
        Assert.Equal("code", message.Type);
        Assert.Equal("1234", message.Text);
        Assert.Equal(result.ProviderMessageId, message.ProviderMessageId);
    }

    [Fact]
    public async Task InMemoryDebug_store_should_group_messages_by_phone_and_type()
    {
        var store = new InMemoryDebugSmsStore();
        var provider = new InMemoryDebugSmsProvider(store);

        await provider.SendAsync(new SmsProviderMessage("+7999", "code", "111111"), CancellationToken.None);
        await provider.SendAsync(new SmsProviderMessage("+7999", "offer", "Купон"), CancellationToken.None);
        await provider.SendAsync(new SmsProviderMessage("+7888", "code", "222222"), CancellationToken.None);

        var groups = (await store.GetAllAsync(CancellationToken.None))
            .GroupBy(x => x.Phone)
            .ToDictionary(x => x.Key, x => x.GroupBy(y => y.Type).ToDictionary(y => y.Key, y => y.Count()));

        Assert.Equal(2, groups.Count);
        Assert.Equal(1, groups["+7999"]["code"]);
        Assert.Equal(1, groups["+7999"]["offer"]);
        Assert.Equal(1, groups["+7888"]["code"]);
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
