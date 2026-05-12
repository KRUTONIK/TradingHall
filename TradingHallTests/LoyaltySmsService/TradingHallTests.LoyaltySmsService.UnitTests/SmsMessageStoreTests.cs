using LoyaltySmsService.Api.Models;
using LoyaltySmsService.Api.Storage;
using Xunit;

namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class SmsMessageStoreTests
{
    [Fact]
    public async Task Add_and_GetAll_should_return_messages_in_store()
    {
        var store = new InMemorySmsMessageStore();
        await store.AddAsync(new SmsMessage(DateTime.UtcNow, "+7999", "code", "code msg", "1234", "test", "sent", "1", null), CancellationToken.None);
        await store.AddAsync(new SmsMessage(DateTime.UtcNow, "+7888", "offer", "offer msg", null, "test", "sent", "2", null), CancellationToken.None);

        var messages = await store.GetAllAsync(CancellationToken.None);

        Assert.Equal(2, messages.Count);
    }

    [Fact]
    public async Task Clear_should_remove_all_messages()
    {
        var store = new InMemorySmsMessageStore();
        await store.AddAsync(new SmsMessage(DateTime.UtcNow, "+7999", "code", "code msg", "1234", "test", "sent", "1", null), CancellationToken.None);

        await store.ClearAsync(CancellationToken.None);

        Assert.Empty(await store.GetAllAsync(CancellationToken.None));
    }

    [Fact]
    public async Task GetAll_should_preserve_insertion_order()
    {
        var store = new InMemorySmsMessageStore();
        await store.AddAsync(new SmsMessage(DateTime.UtcNow, "+7999", "code", "first", "111111", "test", "sent", "1", null), CancellationToken.None);
        await store.AddAsync(new SmsMessage(DateTime.UtcNow, "+7888", "offer", "second", null, "test", "sent", "2", null), CancellationToken.None);

        var items = (await store.GetAllAsync(CancellationToken.None)).ToList();

        Assert.Equal("first", items[0].Text);
        Assert.Equal("second", items[1].Text);
    }
}
