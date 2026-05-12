namespace TradingHallTests.LoyaltySmsServiceTests.IntegrationTests;

public sealed record SmsHistoryItem(
    DateTime CreatedAt,
    string Phone,
    string Type,
    string Text,
    string? Code,
    string Provider,
    string Status,
    string? ProviderMessageId,
    string? ErrorMessage);
