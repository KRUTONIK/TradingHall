using LoyaltySmsService.Abstractions;

namespace LoyaltySmsService.ConsoleDebug;

public sealed class ConsoleDebugSmsProvider : ISmsProvider
{
    private readonly TextWriter _writer;

    public ConsoleDebugSmsProvider()
        : this(Console.Out)
    {
    }

    public ConsoleDebugSmsProvider(TextWriter writer)
    {
        _writer = writer;
    }

    public string Name => "ConsoleDebug";

    public Task<SmsProviderResult> SendAsync(
        SmsProviderMessage message,
        CancellationToken cancellationToken)
    {
        var providerMessageId = $"console-debug-{Guid.NewGuid():N}";

        _writer.WriteLine("--- SMS DEBUG ---");
        _writer.WriteLine($"Id: {providerMessageId}");
        _writer.WriteLine($"Phone: {message.Phone}");
        _writer.WriteLine($"Type: {message.Type}");
        _writer.WriteLine($"Text: {message.Text}");
        _writer.WriteLine("-----------------");

        return Task.FromResult(SmsProviderResult.Sent(Name, providerMessageId));
    }
}
