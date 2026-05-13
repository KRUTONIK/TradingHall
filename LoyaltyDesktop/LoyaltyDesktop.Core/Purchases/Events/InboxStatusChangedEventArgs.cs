
namespace LoyaltyDesktop.Core.Purchases.Events;

public sealed class InboxStatusChangedEventArgs : EventArgs
{
    public InboxStatusChangedEventArgs(string status, bool connected)
    {
        Status = status;
        Connected = connected;
    }

    public string Status { get; }
    public bool Connected { get; }
}
