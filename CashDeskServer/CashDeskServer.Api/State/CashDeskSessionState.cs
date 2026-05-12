using System.Collections.Concurrent;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Http;

namespace CashDeskServer.Api.State;

public sealed class CashDeskSessionState
{
    private const string DefaultSessionKey = "__default";

    private readonly ConcurrentDictionary<string, CashDeskSessionSnapshot> _sessions = new();
    private readonly IHttpContextAccessor? _httpContextAccessor;
    private readonly object _lock = new();
    private string? _defaultWorkstationCode;

    public CashDeskSessionState(IHttpContextAccessor? httpContextAccessor = null)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string? CashierToken => CurrentSession.CashierToken;
    public string? CashierLogin => CurrentSession.CashierLogin;
    public string? CashierName => CurrentSession.CashierName;
    public string? CashierRole => CurrentSession.CashierRole;
    public string? WorkstationCode => CurrentWorkstationCode;

    public bool IsCashierLoggedIn => !string.IsNullOrWhiteSpace(CashierToken);
    public bool IsWorkstationBound => !string.IsNullOrWhiteSpace(CurrentWorkstationCode);
    public bool IsAdmin => string.Equals(CashierRole, "Manager", StringComparison.OrdinalIgnoreCase)
        || string.Equals(CashierRole, "Admin", StringComparison.OrdinalIgnoreCase);

    public void SetCashier(string token, string login, string? cashierName, string role = "Cashier")
    {
        lock (_lock)
        {
            var key = CurrentSessionKey;
            var session = CurrentSession;
            session.CashierToken = token;
            session.CashierLogin = login;
            session.CashierName = string.IsNullOrWhiteSpace(cashierName) ? login : cashierName;
            session.CashierRole = string.IsNullOrWhiteSpace(role) ? "Cashier" : role;
            _sessions[key] = session;
        }
    }

    public void SetWorkstation(string workstationCode)
    {
        if (string.IsNullOrWhiteSpace(workstationCode))
        {
            return;
        }

        lock (_lock)
        {
            var normalized = workstationCode.Trim();
            var oldKey = CurrentSessionKey;
            var session = CurrentSession;

            session.WorkstationCode = normalized;
            _sessions[oldKey] = session;
            _sessions[normalized] = session;
            _defaultWorkstationCode = normalized;
        }
    }

    private string? CurrentWorkstationCode
    {
        get
        {
            // The desktop header selects the session bucket only.
            // It must not make a workstation "bound" by itself: binding happens only after /api/workstation/ensure
            // calls SetWorkstation for the current desktop session.
            var header = _httpContextAccessor?.HttpContext?.Request.Headers[WorkstationCodeProvider.WorkstationCodeHeader].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(header))
            {
                return CurrentSession.WorkstationCode;
            }

            return CurrentSession.WorkstationCode ?? _defaultWorkstationCode;
        }
    }

    private string CurrentSessionKey
    {
        get
        {
            var header = _httpContextAccessor?.HttpContext?.Request.Headers[WorkstationCodeProvider.WorkstationCodeHeader].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(header))
            {
                return header.Trim();
            }

            return _defaultWorkstationCode ?? DefaultSessionKey;
        }
    }

    private CashDeskSessionSnapshot CurrentSession
        => _sessions.GetOrAdd(CurrentSessionKey, _ => new CashDeskSessionSnapshot());

    private sealed class CashDeskSessionSnapshot
    {
        public string? CashierToken { get; set; }
        public string? CashierLogin { get; set; }
        public string? CashierName { get; set; }
        public string? CashierRole { get; set; }
        public string? WorkstationCode { get; set; }
    }
}
