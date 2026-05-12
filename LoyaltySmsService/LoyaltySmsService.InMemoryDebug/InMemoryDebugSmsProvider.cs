using LoyaltySmsService.Abstractions;

namespace LoyaltySmsService.InMemoryDebug;

public sealed class InMemoryDebugSmsProvider : ISmsProvider
{
    private readonly InMemoryDebugSmsStore _store;

    public InMemoryDebugSmsProvider(InMemoryDebugSmsStore store)
    {
        _store = store;
    }

    public string Name => "InMemoryDebug";

    public async Task<SmsProviderResult> SendAsync(
        SmsProviderMessage message,
        CancellationToken cancellationToken)
    {
        var providerMessageId = $"inmemory-debug-{Guid.NewGuid():N}";

        await _store.AddAsync(
            new InMemoryDebugSmsMessage(
                DateTime.UtcNow,
                message.Phone.Trim(),
                message.Type.Trim(),
                message.Text.Trim(),
                providerMessageId),
            cancellationToken);

        return SmsProviderResult.Sent(Name, providerMessageId);
    }
}
