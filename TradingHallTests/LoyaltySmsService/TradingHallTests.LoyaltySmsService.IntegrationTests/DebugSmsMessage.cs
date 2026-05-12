namespace TradingHallTests.LoyaltySmsServiceTests.IntegrationTests;

public sealed record DebugSmsMessage(
    DateTime CreatedAt,
    string Phone,
    string Type,
    string Text,
    string ProviderMessageId);
