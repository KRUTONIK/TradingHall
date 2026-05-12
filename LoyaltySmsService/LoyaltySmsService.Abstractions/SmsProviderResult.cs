namespace LoyaltySmsService.Abstractions;

public sealed record SmsProviderResult(
    bool Success,
    string Provider,
    string? ProviderMessageId,
    string? ErrorMessage)
{
    public static SmsProviderResult Sent(string provider, string? providerMessageId) =>
        new(true, provider, providerMessageId, null);

    public static SmsProviderResult Failed(string provider, string errorMessage) =>
        new(false, provider, null, errorMessage);
}
