using System.Globalization;
using System.Text;

namespace LoyaltyDesktop.Core;

public sealed class RoleAccessService
{
    public bool CanOpenWorkTab(string role) => IsOneOf(role, "cashier", "manager");
    public bool CanOpenCustomerOperationsTab(string role) => IsOneOf(role, "cashier", "manager");
    public bool CanOpenSettingsTab(string role) => IsOneOf(role, "manager");
    public bool CanOpenReportsTab(string role) => IsOneOf(role, "manager");
    public bool CanEditPersonalOffers(string role) => IsOneOf(role, "manager");
    public bool CanExecuteManualOperations(string role) => IsOneOf(role, "manager");

    private static bool IsOneOf(string role, params string[] expected)
        => expected.Contains(role?.Trim() ?? string.Empty, StringComparer.OrdinalIgnoreCase);
}
