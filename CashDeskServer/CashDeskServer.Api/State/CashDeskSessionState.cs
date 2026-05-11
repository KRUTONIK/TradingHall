namespace CashDeskServer.Api.State;

public sealed class CashDeskSessionState
{
    private readonly object _lock = new();

    public string? CashierToken { get; private set; }
    public string? CashierLogin { get; private set; }
    public string? CashierName { get; private set; }
    public string? CashierRole { get; private set; }
    public string? WorkstationCode { get; private set; }

    public bool IsCashierLoggedIn => !string.IsNullOrWhiteSpace(CashierToken);
    public bool IsWorkstationBound => !string.IsNullOrWhiteSpace(WorkstationCode);
    public bool IsAdmin => string.Equals(CashierRole, "Manager", StringComparison.OrdinalIgnoreCase)
        || string.Equals(CashierRole, "Admin", StringComparison.OrdinalIgnoreCase);

    public void SetCashier(string token, string login, string? cashierName, string role = "Cashier")
    {
        lock (_lock)
        {
            CashierToken = token;
            CashierLogin = login;
            CashierName = string.IsNullOrWhiteSpace(cashierName) ? login : cashierName;
            CashierRole = string.IsNullOrWhiteSpace(role) ? "Cashier" : role;
        }
    }

    public void SetWorkstation(string workstationCode)
    {
        lock (_lock)
        {
            WorkstationCode = workstationCode;
        }
    }
}
