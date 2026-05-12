using LoyaltySmsService.Abstractions;
using LoyaltySmsService.Api.Models;
using LoyaltySmsService.Api.Services;
using LoyaltySmsService.Api.Storage;
using Xunit;

namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class LoyaltySmsServiceBehaviorTests
{
    [Fact]
    public async Task SendCode_should_call_provider_and_store_successful_result()
    {
        var provider = new RecordingSmsProvider(SmsProviderResult.Sent("fake", "external-1"));
        var store = new InMemorySmsMessageStore();
        var service = new LoyaltySmsMessageService(provider, store);

        var response = await service.SendCodeAsync(
            new SendCodeRequest { Phone = " +7999 ", Purpose = "login", Code = "123456" },
            CancellationToken.None);

        var message = Assert.Single(await store.GetAllAsync(CancellationToken.None));
        Assert.Equal("sent", response.Status);
        Assert.Equal("+7999", response.Phone);
        Assert.Equal("code", response.Type);
        Assert.Equal("external-1", response.ProviderMessageId);
        Assert.Equal("123456", message.Code);
        Assert.Equal("[login] код 123456", provider.LastMessage?.Text);
    }

    [Fact]
    public async Task SendText_should_store_failed_provider_result()
    {
        var provider = new RecordingSmsProvider(SmsProviderResult.Failed("fake", "provider error"));
        var store = new InMemorySmsMessageStore();
        var service = new LoyaltySmsMessageService(provider, store);

        var response = await service.SendTextAsync(
            new SendTextRequest { Phone = "+7999", Type = "offer", Text = "Новое предложение" },
            CancellationToken.None);

        var message = Assert.Single(await store.GetAllAsync(CancellationToken.None));
        Assert.Equal("failed", response.Status);
        Assert.Equal("provider error", response.ErrorMessage);
        Assert.Equal("failed", message.Status);
        Assert.Equal("offer", message.Type);
    }

    [Fact]
    public async Task Clear_should_remove_all_messages_after_multiple_writes()
    {
        var provider = new RecordingSmsProvider(SmsProviderResult.Sent("fake", "external-1"));
        var store = new InMemorySmsMessageStore();
        var service = new LoyaltySmsMessageService(provider, store);
        await service.SendTextAsync(new SendTextRequest { Phone = "+7999", Type = "offer", Text = "one" }, CancellationToken.None);
        await service.SendTextAsync(new SendTextRequest { Phone = "+7999", Type = "offer", Text = "two" }, CancellationToken.None);

        await service.ClearHistoryAsync(CancellationToken.None);

        Assert.Empty(await store.GetAllAsync(CancellationToken.None));
    }
}
