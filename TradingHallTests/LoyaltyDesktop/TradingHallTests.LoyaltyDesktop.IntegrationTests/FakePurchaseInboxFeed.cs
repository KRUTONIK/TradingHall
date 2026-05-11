using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

internal sealed class FakePurchaseInboxFeed : IPurchaseInboxFeed
{
    public event EventHandler<PendingPurchaseReceivedEventArgs>? PurchaseReceived;
    public event EventHandler<InboxStatusChangedEventArgs>? StatusChanged;

    public bool Started { get; private set; }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        Started = true;
        StatusChanged?.Invoke(this, new InboxStatusChangedEventArgs("connected", true));
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Started = false;
        return Task.CompletedTask;
    }

    public void Publish(PendingPurchaseModel purchase)
    {
        PurchaseReceived?.Invoke(this, new PendingPurchaseReceivedEventArgs(purchase));
    }

    public void Dispose()
    {
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
