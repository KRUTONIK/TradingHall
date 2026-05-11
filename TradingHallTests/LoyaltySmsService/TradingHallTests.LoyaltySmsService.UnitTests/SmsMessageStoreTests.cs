using Xunit;

namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class SmsMessageStoreTests
{
    [Fact]
    public void Add_and_GetAll_should_return_messages_in_store()
    {
        var store = new SmsMessageStore();
        store.Add(new SmsMessage(DateTime.UtcNow, "+7999", "code", "code msg", "1234"));
        store.Add(new SmsMessage(DateTime.UtcNow, "+7888", "offer", "offer msg", null));

        var messages = store.GetAll();

        Assert.Equal(2, messages.Count);
    }

    [Fact]
    public void Clear_should_remove_all_messages()
    {
        var store = new SmsMessageStore();
        store.Add(new SmsMessage(DateTime.UtcNow, "+7999", "code", "code msg", "1234"));

        store.Clear();

        Assert.Empty(store.GetAll());
    }
}
