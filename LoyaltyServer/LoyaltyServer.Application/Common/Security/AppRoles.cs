namespace LoyaltyServer.Application.Common.Security;

public static class AppRoles
{
    public const string Cashier = "Cashier";
    public const string Manager = "Manager";
    public const string Client = "Client";

    public const string CashierOrManager = Cashier + "," + Manager;
}
