using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class MessagesControllerTests
{
    [Fact]
    public void SendCode_should_add_message_and_return_ok()
    {
        var store = new SmsMessageStore();
        var logger = new Mock<ILogger<MessagesController>>();
        var controller = new MessagesController(store, logger.Object);

        var result = controller.SendCode(new SendCodeRequest("+7999", "login", "1234"));

        Assert.IsType<OkObjectResult>(result);
        var message = Assert.Single(store.GetAll());
        Assert.Equal("+7999", message.Phone);
        Assert.Equal("code", message.Type);
        Assert.Equal("1234", message.Code);
    }

    [Fact]
    public void SendText_should_add_message_and_return_ok()
    {
        var store = new SmsMessageStore();
        var logger = new Mock<ILogger<MessagesController>>();
        var controller = new MessagesController(store, logger.Object);

        var result = controller.SendText(new SendTextRequest("+7999", "offer", "Новое предложение"));

        Assert.IsType<OkObjectResult>(result);
        var message = Assert.Single(store.GetAll());
        Assert.Equal("+7999", message.Phone);
        Assert.Equal("offer", message.Type);
        Assert.Null(message.Code);
    }

    [Fact]
    public void History_should_return_all_messages()
    {
        var store = new SmsMessageStore();
        store.Add(new SmsMessage(DateTime.UtcNow, "+7999", "offer", "msg", null));
        var logger = new Mock<ILogger<MessagesController>>();
        var controller = new MessagesController(store, logger.Object);

        var result = controller.History();

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(ok.Value);
    }

    [Fact]
    public void Clear_should_empty_history_and_return_ok()
    {
        var store = new SmsMessageStore();
        store.Add(new SmsMessage(DateTime.UtcNow, "+7999", "offer", "msg", null));
        var logger = new Mock<ILogger<MessagesController>>();
        var controller = new MessagesController(store, logger.Object);

        var result = controller.Clear();

        Assert.IsType<OkObjectResult>(result);
        Assert.Empty(store.GetAll());
    }
}
