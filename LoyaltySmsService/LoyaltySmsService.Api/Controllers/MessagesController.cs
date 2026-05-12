using LoyaltySmsService.Api.Models;
using LoyaltySmsService.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace LoyaltySmsService.Api.Controllers;

[ApiController]
[Route("api/messages")]
public sealed class MessagesController : ControllerBase
{
    private readonly LoyaltySmsMessageService _messageService;

    public MessagesController(LoyaltySmsMessageService messageService)
    {
        _messageService = messageService;
    }

    [HttpPost("send-code")]
    public async Task<IActionResult> SendCode(
        [FromBody] SendCodeRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateCodeRequest(request);
        if (validationError is not null)
        {
            return BadRequest(new { error = validationError });
        }

        var response = await _messageService.SendCodeAsync(request, cancellationToken);
        return ToActionResult(response);
    }

    [HttpPost("send-text")]
    public async Task<IActionResult> SendText(
        [FromBody] SendTextRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateTextRequest(request);
        if (validationError is not null)
        {
            return BadRequest(new { error = validationError });
        }

        var response = await _messageService.SendTextAsync(request, cancellationToken);
        return ToActionResult(response);
    }

    [HttpGet("history")]
    public Task<IReadOnlyCollection<SmsMessage>> History(CancellationToken cancellationToken)
    {
        return _messageService.GetHistoryAsync(cancellationToken);
    }

    [HttpDelete("history")]
    public async Task<IActionResult> Clear(CancellationToken cancellationToken)
    {
        await _messageService.ClearHistoryAsync(cancellationToken);
        return Ok(new { status = "cleared" });
    }

    private static IActionResult ToActionResult(SendSmsResponse response)
    {
        if (response.Status == "sent")
        {
            return new OkObjectResult(response);
        }

        return new ObjectResult(response)
        {
            StatusCode = StatusCodes.Status502BadGateway
        };
    }

    private static string? ValidateCodeRequest(SendCodeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Phone))
        {
            return "Номер телефона не указан";
        }

        if (string.IsNullOrWhiteSpace(request.Purpose))
        {
            return "Назначение SMS-кода не указано";
        }

        if (string.IsNullOrWhiteSpace(request.Code))
        {
            return "SMS-код не указан";
        }

        return null;
    }

    private static string? ValidateTextRequest(SendTextRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Phone))
        {
            return "Номер телефона не указан";
        }

        if (string.IsNullOrWhiteSpace(request.Type))
        {
            return "Тип SMS-сообщения не указан";
        }

        if (string.IsNullOrWhiteSpace(request.Text))
        {
            return "Текст SMS-сообщения не указан";
        }

        return null;
    }
}
