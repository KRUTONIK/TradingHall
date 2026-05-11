using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class LoyaltySmsServiceBehaviorTests
{
    [Fact]
    public void SmsMessageStore_should_preserve_insertion_order()
    {
        var store = new SmsMessageStore();
        store.Add(new SmsMessage(DateTime.UtcNow, "+7999", "code", "first", "111111"));
        store.Add(new SmsMessage(DateTime.UtcNow, "+7888", "offer", "second", null));

        var items = store.GetAll().ToList();

        Assert.Equal(2, items.Count);
        Assert.Equal("first", items[0].Text);
        Assert.Equal("second", items[1].Text);
    }

    [Fact]
    public void SendCode_should_return_phone_and_type_in_payload()
    {
        var controller = new MessagesController(new SmsMessageStore(), new Mock<ILogger<MessagesController>>().Object);

        var result = controller.SendCode(new SendCodeRequest("+7999", "login", "123456"));

        var ok = Assert.IsType<OkObjectResult>(result);
        var json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        Assert.Contains("\\u002B7999", json);
        Assert.Contains("code", json);
    }

    [Fact]
    public void Clear_should_remove_all_messages_after_multiple_writes()
    {
        var store = new SmsMessageStore();
        var controller = new MessagesController(store, new Mock<ILogger<MessagesController>>().Object);
        controller.SendText(new SendTextRequest("+7999", "offer", "one"));
        controller.SendText(new SendTextRequest("+7999", "offer", "two"));

        controller.Clear();

        Assert.Empty(store.GetAll());
    }
}
