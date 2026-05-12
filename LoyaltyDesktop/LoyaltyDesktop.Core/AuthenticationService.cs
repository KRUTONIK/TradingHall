using System.Globalization;
using System.Text;

namespace LoyaltyDesktop.Core;

public sealed class AuthenticationService
{
    private readonly IAuthApiClient _authApiClient;
    private readonly SessionContext _sessionContext;
    private readonly ITokenStore _tokenStore;
    private readonly InputValidator _validator;

    public AuthenticationService(IAuthApiClient authApiClient, SessionContext sessionContext, ITokenStore tokenStore, InputValidator validator)
    {
        _authApiClient = authApiClient;
        _sessionContext = sessionContext;
        _tokenStore = tokenStore;
        _validator = validator;
    }

    public async Task<CashierProfileModel> LoginAsync(string login, string password, CancellationToken ct)
    {
        _validator.ValidateLogin(login, password);
        var token = await _authApiClient.LoginCashierAsync(login, password, ct);
        var session = new SessionToken(token.AccessToken, token.ExpiresAt, token.Role, login)
        {
            ActorId = token.ActorId,
            DisplayName = token.DisplayName
        };
        _sessionContext.Set(session);
        await _tokenStore.SaveAsync(session, ct);
        return new CashierProfileModel(login, token.Role, token.ExpiresAt, token.ActorId, token.DisplayName);
    }

    public async Task LogoutAsync(CancellationToken ct)
    {
        _sessionContext.Clear();
        await _tokenStore.ClearAsync(ct);
    }

    public async Task<bool> TryRestoreSessionAsync(CancellationToken ct)
    {
        var token = await _tokenStore.LoadAsync(ct);
        if (token is null || token.ExpiresAt <= DateTime.UtcNow)
            return false;

        _sessionContext.Set(token);
        return true;
    }
}
