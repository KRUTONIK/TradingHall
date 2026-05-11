namespace LoyaltyServer.Domain.Entities;

public sealed class Purchase
{
    public int Id { get; set; }
    public decimal SpentBonuses { get; set; }
    public decimal EarnedBonuses { get; set; }
    public int CashierId { get; set; }
    public int CustomerId { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? CouponId { get; set; }
}
