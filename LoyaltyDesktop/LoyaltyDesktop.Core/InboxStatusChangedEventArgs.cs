using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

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
