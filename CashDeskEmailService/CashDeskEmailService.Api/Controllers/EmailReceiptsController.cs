using System.Text.RegularExpressions;
using CashDeskEmailService.Api.Models;
using CashDeskEmailService.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CashDeskEmailService.Api.Controllers;

[ApiController]
[Route("api/email-receipts")]
public sealed class EmailReceiptsController : ControllerBase
{
    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly ICashDeskEmailService _emailReceiptService;

    public EmailReceiptsController(ICashDeskEmailService emailReceiptService)
    {
        _emailReceiptService = emailReceiptService;
    }

    [HttpPost("send")]
    public async Task<IActionResult> Send(
        [FromBody] SendReceiptEmailRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateRequest(request);
        if (validationError is not null)
        {
            return BadRequest(new { error = validationError });
        }

        var response = await _emailReceiptService.SendReceiptAsync(request, cancellationToken);
        return Ok(response);
    }

    [HttpGet("{messageId}")]
    public async Task<IActionResult> Get(
        [FromRoute] string messageId,
        CancellationToken cancellationToken)
    {
        var message = await _emailReceiptService.GetMessageAsync(messageId, cancellationToken);
        if (message is null)
        {
            return NotFound(new { error = "Сообщение не найдено" });
        }

        return Ok(message);
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        return Ok(await _emailReceiptService.GetMessagesAsync(cancellationToken));
    }

    private static string? ValidateRequest(SendReceiptEmailRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CustomerEmail))
        {
            return "Введите email покупателя";
        }

        if (!EmailRegex.IsMatch(request.CustomerEmail.Trim()))
        {
            return "Некорректный email";
        }

        if (string.Equals(request.DocumentType, EmailDocumentTypes.Invoice, StringComparison.OrdinalIgnoreCase))
        {
            if (request.Invoice is null)
            {
                return "PDF-документ не сформирован";
            }

            if (string.IsNullOrWhiteSpace(request.Invoice.InvoiceNumber) || request.Invoice.TotalAmount <= 0)
            {
                return "PDF-документ не сформирован";
            }

            return null;
        }

        if (request.Receipt is null)
        {
            return "PDF-документ не сформирован";
        }

        if (string.IsNullOrWhiteSpace(request.Receipt.LocalReceiptId) || request.Receipt.TotalAmount <= 0)
        {
            return "PDF-документ не сформирован";
        }

        return null;
    }
}
