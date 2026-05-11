namespace TradingHallERP.Domain.Entities;

public sealed class Cashier
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Login { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = "Cashier";
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
}
