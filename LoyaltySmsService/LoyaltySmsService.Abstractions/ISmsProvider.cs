namespace LoyaltySmsService.Abstractions;

public interface ISmsProvider
{
    string Name { get; }

    Task<SmsProviderResult> SendAsync(
        SmsProviderMessage message,
        CancellationToken cancellationToken);
}
