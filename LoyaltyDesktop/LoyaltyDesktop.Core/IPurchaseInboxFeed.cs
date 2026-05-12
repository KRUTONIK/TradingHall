using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public interface IPurchaseInboxFeed : IDisposable, IAsyncDisposable
{
    event EventHandler<PendingPurchaseReceivedEventArgs>? PurchaseReceived;
    event EventHandler<InboxStatusChangedEventArgs>? StatusChanged;
    Task StartAsync(CancellationToken cancellationToken);
    Task StopAsync(CancellationToken cancellationToken);
}
