using LoyaltySmsService.Abstractions;
using LoyaltySmsService.Ntfy;
using LoyaltySmsService.SmsRu;
using Xunit;

namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class SmsProviderTests
{
    [Fact]
    public async Task Ntfy_dry_run_should_return_success_without_http_call()
    {
        var provider = new NtfySmsProvider(new HttpClient(new FailingHandler()), "demo", dryRun: true);

        var result = await provider.SendAsync(new SmsProviderMessage("+7999", "code", "1234"), CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal("Ntfy", result.Provider);
        Assert.StartsWith("ntfy-dry-run-", result.ProviderMessageId);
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
}
