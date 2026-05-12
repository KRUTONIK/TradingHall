using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record PersonalOfferModel(int Id, string StatusType, string? Code, int? OwnerCustomerId, string Name, string? Description, DateTime StartDate, DateTime EndDate, string DiscountType, decimal DiscountValue, string BonusAccrualType, decimal BonusValue, string Applicability, int? TargetProductId, int? TargetCategoryId, decimal MinReceiptAmount)
{
    public string? OwnerCustomerPhone { get; init; }
    public string? TargetProductName { get; init; }
    public string? TargetCategoryName { get; init; }
    public string OfferTypeDisplay => string.IsNullOrWhiteSpace(Code) ? "Акция" : "Купон";
    public string StatusDisplay => StatusType switch
    {
        "Active" => "Активно",
        "Archived" => "Архив",
        _ => StatusType
    };
    public string DiscountDisplay => DiscountType switch
    {
        "Percent" => $"{DiscountValue:0.##}%",
        "Fixed" => $"{DiscountValue:0.##} руб.",
        _ => $"{DiscountValue:0.##}"
    };
    public string BonusDisplay => BonusAccrualType switch
    {
        "Percent" => $"{BonusValue:0.##}%",
        "Fixed" => $"{BonusValue:0.##}",
        _ => $"{BonusValue:0.##}"
    };
    public string ApplicabilityDisplay => Applicability switch
    {
        "AllReceipt" => "Весь чек",
        "Product" => TargetProductName ?? (TargetProductId.HasValue ? $"Товар №{TargetProductId.Value}" : "Товар"),
        "Category" => TargetCategoryName ?? (TargetCategoryId.HasValue ? $"Категория №{TargetCategoryId.Value}" : "Категория"),
        _ => Applicability
    };
}
