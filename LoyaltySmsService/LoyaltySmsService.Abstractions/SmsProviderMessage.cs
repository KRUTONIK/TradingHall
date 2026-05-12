namespace LoyaltySmsService.Abstractions;

public sealed record SmsProviderMessage(
    string Phone,
    string Type,
    string Text);
