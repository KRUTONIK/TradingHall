using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed class PendingPurchaseReceivedEventArgs : EventArgs
{
    public PendingPurchaseReceivedEventArgs(PendingPurchaseModel purchase) => Purchase = purchase;
    public PendingPurchaseModel Purchase { get; }
}
