using LoyaltySmsService.Abstractions;

namespace TradingHallTests.LoyaltySmsServiceTests.UnitTests;

public sealed class RecordingSmsProvider : ISmsProvider
{
    private readonly SmsProviderResult _result;

    public RecordingSmsProvider(SmsProviderResult result)
    {
        _result = result;
    }

    public string Name => "fake";
    public SmsProviderMessage? LastMessage { get; private set; }

    public Task<SmsProviderResult> SendAsync(SmsProviderMessage message, CancellationToken cancellationToken)
    {
        LastMessage = message;
        return Task.FromResult(_result);
    }
}
