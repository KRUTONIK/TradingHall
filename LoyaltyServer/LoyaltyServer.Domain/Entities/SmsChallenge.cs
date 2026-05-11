namespace LoyaltyServer.Domain.Entities;

public sealed class SmsChallenge
{
    public Guid Id { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string Purpose { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? PayloadJson { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool IsUsed { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ConfirmedAt { get; set; }
}
