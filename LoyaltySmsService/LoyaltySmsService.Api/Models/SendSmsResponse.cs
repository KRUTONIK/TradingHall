namespace LoyaltySmsService.Api.Models;

public sealed record SendSmsResponse(
    string Status,
    string Phone,
    string Type,
    string Provider,
    string? ProviderMessageId,
    string? ErrorMessage);
