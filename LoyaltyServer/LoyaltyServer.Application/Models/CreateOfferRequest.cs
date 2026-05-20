using System.Text.RegularExpressions;
using LoyaltyServer.Application.Common.Exceptions;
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
    private static readonly Regex CouponCodeRegex = new(@"^[A-Z0-9][A-Z0-9_-]{3,31}$", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public string? OwnerCustomerPhone { get; init; }

    public bool IsCoupon
        => !string.IsNullOrWhiteSpace(Code)
           || OwnerCustomerId.HasValue
           || !string.IsNullOrWhiteSpace(OwnerCustomerPhone);

    public void Validate()
    {
        ValidationRules.OneOf(StatusType, nameof(StatusType), "Active", "Archived");
        ValidationRules.Required(Name, "Название акции или купона обязательно.");
        ValidationRules.Required(Description, "Описание акции или купона обязательно.");
        if (EndDate <= StartDate)
        {
            throw new ValidationExceptionEx("Дата окончания должна быть позже даты начала.");
        }

        ValidationRules.OneOf(DiscountType, nameof(DiscountType), "Fixed", "Percent");
        ValidationRules.OneOf(BonusAccrualType, nameof(BonusAccrualType), "Fixed", "Percent");
        ValidationRules.OneOf(Applicability, nameof(Applicability), "AllReceipt", "Product", "Category");
        ValidateDiscountValue(DiscountType, DiscountValue);
        ValidateValueByType(BonusAccrualType, BonusValue, "Бонусное начисление");
        ValidationRules.NonNegative(MinReceiptAmount, "Минимальная сумма чека не может быть отрицательной.");

        if (string.Equals(DiscountType, "Fixed", StringComparison.OrdinalIgnoreCase)
            && DiscountValue > 0m
            && MinReceiptAmount <= DiscountValue)
        {
            throw new ValidationExceptionEx($"Минимальная сумма чека должна быть больше фиксированной скидки минимум на 1 рубль. Для скидки {DiscountValue:0.##} руб. укажите минимальный чек не меньше {DiscountValue + 1m:0.##} руб.");
        }

        if (IsCoupon)
        {
            ValidationRules.Required(Code, "Для купона нужно указать промокод.");
            ValidateCouponCode(Code!);
            if (OwnerCustomerId is <= 0)
            {
                throw new ValidationExceptionEx("Идентификатор владельца купона должен быть положительным.");
            }

            if (!OwnerCustomerId.HasValue && string.IsNullOrWhiteSpace(OwnerCustomerPhone))
            {
                throw new ValidationExceptionEx("Для купона нужно указать телефон покупателя.");
            }

            if (!string.IsNullOrWhiteSpace(OwnerCustomerPhone))
            {
                PhoneValidator.EnsureValid(OwnerCustomerPhone);
            }
        }

        if (string.Equals(Applicability, "Product", StringComparison.OrdinalIgnoreCase) && TargetProductId is null or <= 0)
        {
            throw new ValidationExceptionEx("Для акции или купона на товар нужно выбрать товар.");
        }

        if (string.Equals(Applicability, "Category", StringComparison.OrdinalIgnoreCase) && TargetCategoryId is null or <= 0)
        {
            throw new ValidationExceptionEx("Для акции или купона на категорию нужно выбрать категорию.");
        }
    }

    public static void ValidateCouponCode(string code)
    {
        var trimmed = code.Trim();
        if (trimmed.Length is < 4 or > 32 || !CouponCodeRegex.IsMatch(trimmed))
        {
            throw new ValidationExceptionEx("Промокод должен содержать 4–32 символа: латинские буквы, цифры, дефис или подчёркивание. Первый символ должен быть буквой или цифрой.");
        }
    }

    private static void ValidateDiscountValue(string type, decimal value)
    {
        if (string.Equals(type, "Percent", StringComparison.OrdinalIgnoreCase))
        {
            if (value < 0m || value >= 100m)
            {
                throw new ValidationExceptionEx("Скидка в процентах должна быть от 0 до 99,99. Скидка 100% запрещена, потому что чек нельзя занулять.");
            }
        }
        else
        {
            ValidationRules.NonNegative(value, "Скидка не может быть отрицательной.");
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
