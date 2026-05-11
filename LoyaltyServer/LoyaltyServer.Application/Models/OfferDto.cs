namespace LoyaltyServer.Application.Models;

public sealed record OfferDto(
    int Id,
    string StatusType,
    string? Code,
    int? OwnerCustomerId,
    string Name,
    string? Description,
    DateTime StartDate,
    DateTime EndDate,
    string DiscountType,
    decimal DiscountValue,
    string BonusAccrualType,
    decimal BonusValue,
    string Applicability,
    int? TargetProductId,
    int? TargetCategoryId,
    decimal MinReceiptAmount)
{
    public string? OwnerCustomerPhone { get; init; }
    public string? TargetProductName { get; init; }
    public string? TargetCategoryName { get; init; }

    public string TargetText => Applicability switch
    {
        "Product" => TargetProductName ?? (TargetProductId.HasValue ? $"Товар №{TargetProductId.Value}" : "Товар"),
        "Category" => TargetCategoryName ?? (TargetCategoryId.HasValue ? $"Категория №{TargetCategoryId.Value}" : "Категория"),
        _ => "Весь чек"
    };
}
