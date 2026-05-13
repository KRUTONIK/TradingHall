
namespace LoyaltyDesktop.Core.Purchases.Events;

public sealed class PendingPurchaseReceivedEventArgs : EventArgs
{
    public PendingPurchaseReceivedEventArgs(PendingPurchaseModel purchase) => Purchase = purchase;
    public PendingPurchaseModel Purchase { get; }
}
