namespace LoyaltyServer.Application.Abstractions;

public interface ILoyaltySmsService
{
    Task SendCodeAsync(string phone, string purpose, string code, CancellationToken cancellationToken);
    Task SendTextAsync(string phone, string type, string text, CancellationToken cancellationToken);
    Task<bool> PingAsync(CancellationToken cancellationToken);
}
