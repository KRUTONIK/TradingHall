
namespace LoyaltyDesktop.Core.Purchases.Contracts;

public interface IPurchaseInboxFeed : IDisposable, IAsyncDisposable
{
    event EventHandler<PendingPurchaseReceivedEventArgs>? PurchaseReceived;
    event EventHandler<InboxStatusChangedEventArgs>? StatusChanged;
    Task StartAsync(CancellationToken cancellationToken);
    Task StopAsync(CancellationToken cancellationToken);
}
