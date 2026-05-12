using LoyaltySmsService.Abstractions;
using LoyaltySmsService.Api.Controllers;
using LoyaltySmsService.Api.Models;
using LoyaltySmsService.Api.Services;
using LoyaltySmsService.Api.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class MessagesControllerTests
{
    [Fact]
    public async Task SendCode_should_return_ok_for_successful_send()
    {
        var controller = CreateController(SmsProviderResult.Sent("fake", "id"));

        var result = await controller.SendCode(
            new SendCodeRequest { Phone = "+7999", Purpose = "login", Code = "1234" },
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<SendSmsResponse>(ok.Value);
        Assert.Equal("+7999", response.Phone);
        Assert.Equal("code", response.Type);
    }

    [Fact]
    public async Task SendText_should_return_bad_gateway_for_provider_failure()
    {
        var controller = CreateController(SmsProviderResult.Failed("fake", "error"));

        var result = await controller.SendText(
            new SendTextRequest { Phone = "+7999", Type = "offer", Text = "Новое предложение" },
            CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status502BadGateway, objectResult.StatusCode);
    }

    [Fact]
    public async Task SendCode_should_validate_required_fields()
    {
        var controller = CreateController(SmsProviderResult.Sent("fake", "id"));

        var result = await controller.SendCode(
            new SendCodeRequest { Phone = "", Purpose = "login", Code = "1234" },
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task History_should_return_all_messages()
    {
        var store = new InMemorySmsMessageStore();
        await store.AddAsync(new SmsMessage(DateTime.UtcNow, "+7999", "offer", "msg", null, "fake", "sent", "1", null), CancellationToken.None);
        var controller = new MessagesController(new LoyaltySmsMessageService(new RecordingSmsProvider(SmsProviderResult.Sent("fake", "id")), store));

        var result = await controller.History(CancellationToken.None);

        Assert.Single(result);
    }

    [Fact]
    public async Task Clear_should_empty_history_and_return_ok()
    {
        var store = new InMemorySmsMessageStore();
        await store.AddAsync(new SmsMessage(DateTime.UtcNow, "+7999", "offer", "msg", null, "fake", "sent", "1", null), CancellationToken.None);
        var controller = new MessagesController(new LoyaltySmsMessageService(new RecordingSmsProvider(SmsProviderResult.Sent("fake", "id")), store));

        var result = await controller.Clear(CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        Assert.Empty(await store.GetAllAsync(CancellationToken.None));
    }

    private static MessagesController CreateController(SmsProviderResult providerResult)
    {
        var service = new LoyaltySmsMessageService(
            new RecordingSmsProvider(providerResult),
            new InMemorySmsMessageStore());

        return new MessagesController(service);
    }
}
