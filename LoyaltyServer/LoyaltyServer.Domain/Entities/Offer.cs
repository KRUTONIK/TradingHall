namespace LoyaltyServer.Domain.Entities;

public sealed class Offer
{
    public int Id { get; set; }
    public string StatusType { get; set; } = "Active";
    public string? Code { get; set; }
    public int? OwnerCustomerId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string DiscountType { get; set; } = "Percent";
    public decimal DiscountValue { get; set; }
    public string BonusAccrualType { get; set; } = "Fixed";
    public decimal BonusValue { get; set; }
    public string Applicability { get; set; } = "AllReceipt";
    public int? TargetProductId { get; set; }
    public int? TargetCategoryId { get; set; }
    public decimal MinReceiptAmount { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
}
