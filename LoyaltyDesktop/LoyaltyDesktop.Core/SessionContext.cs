using System.Globalization;
using System.Text;

namespace LoyaltyDesktop.Core;

public sealed class SessionContext
{
    public SessionToken? CurrentToken { get; private set; }
    public bool IsAuthenticated => CurrentToken is not null && CurrentToken.ExpiresAt > DateTime.UtcNow;
    public string Role => CurrentToken?.Role ?? string.Empty;
    public void Set(SessionToken token) => CurrentToken = token;
    public void Clear() => CurrentToken = null;
}
