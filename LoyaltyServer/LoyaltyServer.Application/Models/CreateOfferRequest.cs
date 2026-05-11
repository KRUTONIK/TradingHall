using LoyaltyServer.Application.Common.Validation;

namespace LoyaltyServer.Application.Models;

public sealed record CreateOfferRequest(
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
    decimal MinReceiptAmount) : IValidatableRequest
{
    public string? OwnerCustomerPhone { get; init; }

    public bool IsCoupon
        => !string.IsNullOrWhiteSpace(Code)
           || OwnerCustomerId.HasValue
           || !string.IsNullOrWhiteSpace(OwnerCustomerPhone);

    public void Validate()
    {
        ValidationRules.OneOf(StatusType, nameof(StatusType), "Active", "Archived");
        ValidationRules.Required(Name, "Название акции или купона обязательно.");
        if (EndDate <= StartDate)
        {
            throw new LoyaltyServer.Application.Common.Exceptions.ValidationExceptionEx("Дата окончания должна быть позже даты начала.");
        }

        ValidationRules.OneOf(DiscountType, nameof(DiscountType), "Fixed", "Percent");
        ValidationRules.OneOf(BonusAccrualType, nameof(BonusAccrualType), "Fixed", "Percent");
        ValidationRules.OneOf(Applicability, nameof(Applicability), "AllReceipt", "Product", "Category");
        ValidateValueByType(DiscountType, DiscountValue, "Скидка");
        ValidateValueByType(BonusAccrualType, BonusValue, "Бонусное начисление");
        ValidationRules.NonNegative(MinReceiptAmount, "Минимальная сумма чека не может быть отрицательной.");

        if (IsCoupon)
        {
            ValidationRules.Required(Code, "Для купона нужно указать промокод.");
            if (OwnerCustomerId is <= 0)
            {
                throw new LoyaltyServer.Application.Common.Exceptions.ValidationExceptionEx("Идентификатор владельца купона должен быть положительным.");
            }

            if (!OwnerCustomerId.HasValue && string.IsNullOrWhiteSpace(OwnerCustomerPhone))
            {
                throw new LoyaltyServer.Application.Common.Exceptions.ValidationExceptionEx("Для купона нужно указать телефон покупателя.");
            }

            if (!string.IsNullOrWhiteSpace(OwnerCustomerPhone))
            {
                PhoneValidator.EnsureValid(OwnerCustomerPhone.Trim());
            }
        }

        if (string.Equals(Applicability, "Product", StringComparison.OrdinalIgnoreCase) && TargetProductId is null or <= 0)
        {
            throw new LoyaltyServer.Application.Common.Exceptions.ValidationExceptionEx("Для акции или купона на товар нужно выбрать товар.");
        }

        if (string.Equals(Applicability, "Category", StringComparison.OrdinalIgnoreCase) && TargetCategoryId is null or <= 0)
        {
            throw new LoyaltyServer.Application.Common.Exceptions.ValidationExceptionEx("Для акции или купона на категорию нужно выбрать категорию.");
        }
    }

    private static void ValidateValueByType(string type, decimal value, string caption)
    {
        if (string.Equals(type, "Percent", StringComparison.OrdinalIgnoreCase))
        {
            ValidationRules.Percent(value, $"{caption} в процентах должно быть от 0 до 100.");
        }
        else
        {
            ValidationRules.NonNegative(value, $"{caption} не может быть отрицательным.");
        }
    }
}
