namespace LoyaltySmsService.InMemoryDebug;

public sealed record InMemoryDebugSmsMessage(
    DateTime CreatedAt,
    string Phone,
    string Type,
    string Text,
    string ProviderMessageId);
