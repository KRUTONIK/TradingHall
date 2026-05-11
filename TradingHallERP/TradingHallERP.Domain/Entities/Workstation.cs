namespace TradingHallERP.Domain.Entities;

public sealed class Workstation
{
    public int Id { get; set; }
    public string WorkstationCode { get; set; } = string.Empty;
    public string MachineName { get; set; } = string.Empty;
    public bool CashdeskAttached { get; set; }
    public bool LoyaltyAttached { get; set; }
    public DateTime LastSeenAt { get; set; }
    public string State { get; set; } = "Pending";
}
