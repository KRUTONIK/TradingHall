using System.Globalization;
using System.Text;

namespace LoyaltyDesktop.Core;

public sealed class InputValidator
{
    public void ValidateLogin(string login, string password)
    {
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
            throw new DesktopApiException("validation_failed", "Логин и пароль обязательны.");
    }

    public void ValidatePhone(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            throw new DesktopApiException("validation_failed", "Телефон обязателен.");

        var trimmed = phone.Trim();
        if (trimmed.Length < 10 || trimmed.Length > 20)
            throw new DesktopApiException("validation_failed", "Телефон должен содержать от 10 до 20 символов.");

        for (var i = 0; i < trimmed.Length; i++)
        {
            var ch = trimmed[i];
            if (char.IsDigit(ch)) continue;
            if (ch == '+' && i == 0) continue;
            throw new DesktopApiException("validation_failed", "Телефон может содержать только цифры и знак + в начале.");
        }
    }

    public void ValidateCustomerRegistration(string phone, string name)
    {
        ValidatePhone(phone);
        if (string.IsNullOrWhiteSpace(name))
            throw new DesktopApiException("validation_failed", "Имя обязательно.");
    }

    public void ValidateCustomerRecovery(string oldPhone, string name, string newPhone)
    {
        ValidatePhone(oldPhone);
        ValidatePhone(newPhone);
        if (string.IsNullOrWhiteSpace(name))
            throw new DesktopApiException("validation_failed", "Имя обязательно.");
    }

    public void ValidateConfirmationCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DesktopApiException("validation_failed", "Код подтверждения обязателен.");
    }

    public void ValidateLoyaltyCalculation(string deviceCode, decimal initialAmount, decimal requestedBonuses, IReadOnlyCollection<PurchaseItemInput> items)
    {
        if (string.IsNullOrWhiteSpace(deviceCode))
            throw new DesktopApiException("validation_failed", "Нужно указать код устройства.");
        if (initialAmount <= 0)
            throw new DesktopApiException("validation_failed", "Сумма чека должна быть больше нуля.");
        if (requestedBonuses < 0)
            throw new DesktopApiException("validation_failed", "Количество бонусов к списанию не может быть отрицательным.");
        if (items.Count == 0)
            throw new DesktopApiException("validation_failed", "В чеке должна быть хотя бы одна позиция.");
        if (items.Any(x => x.ProductId <= 0 || x.Quantity <= 0 || x.Price <= 0 || x.CategoryId is <= 0))
            throw new DesktopApiException("validation_failed", "Товар, количество, цена и категория должны иметь корректные значения.");

        var itemsTotal = items.Sum(x => x.Total);
        if (Math.Abs(itemsTotal - initialAmount) > 0.01m)
            throw new DesktopApiException("validation_failed", "Сумма чека не совпадает с суммой товарных позиций.");
    }

    public void ValidateManualOperation(string phone, decimal delta, string reason)
    {
        ValidatePhone(phone);
        if (delta == 0)
            throw new DesktopApiException("validation_failed", "Изменение бонусного баланса не может быть нулевым.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new DesktopApiException("validation_failed", "Нужно указать причину ручной операции.");
    }

    public void ValidateOffer(PersonalOfferModel offer)
    {
        if (string.IsNullOrWhiteSpace(offer.Name))
            throw new DesktopApiException("validation_failed", "Название акции или купона обязательно.");
        if (offer.EndDate <= offer.StartDate)
            throw new DesktopApiException("validation_failed", "Дата окончания должна быть позже даты начала.");
        ValidateType(offer.StatusType, "Статус", "Active", "Archived");
        ValidateType(offer.DiscountType, "Тип скидки", "Fixed", "Percent");
        ValidateType(offer.BonusAccrualType, "Тип бонусов", "Fixed", "Percent");
        ValidateType(offer.Applicability, "Применимость", "AllReceipt", "Product", "Category");
        ValidateValue(offer.DiscountType, offer.DiscountValue, "Скидка");
        ValidateValue(offer.BonusAccrualType, offer.BonusValue, "Бонусы");
        if (offer.MinReceiptAmount < 0) throw new DesktopApiException("validation_failed", "Минимальная сумма чека не может быть отрицательной.");

        var isCoupon = !string.IsNullOrWhiteSpace(offer.Code)
                       || offer.OwnerCustomerId.HasValue
                       || !string.IsNullOrWhiteSpace(offer.OwnerCustomerPhone);
        if (isCoupon)
        {
            if (string.IsNullOrWhiteSpace(offer.Code))
                throw new DesktopApiException("validation_failed", "Для купона нужно указать промокод.");
            if (!offer.OwnerCustomerId.HasValue && string.IsNullOrWhiteSpace(offer.OwnerCustomerPhone))
                throw new DesktopApiException("validation_failed", "Для купона нужно указать телефон покупателя.");
            if (offer.OwnerCustomerId is <= 0)
                throw new DesktopApiException("validation_failed", "Идентификатор покупателя должен быть положительным.");
            if (!string.IsNullOrWhiteSpace(offer.OwnerCustomerPhone))
                ValidatePhone(offer.OwnerCustomerPhone);
        }

        if (offer.Applicability == "Product" && offer.TargetProductId is null or <= 0) throw new DesktopApiException("validation_failed", "Для предложения на товар выберите товар.");
        if (offer.Applicability == "Category" && offer.TargetCategoryId is null or <= 0) throw new DesktopApiException("validation_failed", "Для предложения на категорию выберите категорию.");
    }

    public void ValidateReportPeriod(DateTime from, DateTime to)
    {
        if (to < from)
            throw new DesktopApiException("validation_failed", "Дата окончания периода не может быть раньше даты начала.");
    }

    private static void ValidateType(string value, string caption, params string[] allowed)
    {
        if (!allowed.Contains(value, StringComparer.OrdinalIgnoreCase))
            throw new DesktopApiException("validation_failed", $"{caption}: допустимые значения — {string.Join(", ", allowed)}.");
    }

    private static void ValidateValue(string type, decimal value, string caption)
    {
        if (type == "Percent" && (value < 0 || value > 100))
            throw new DesktopApiException("validation_failed", $"{caption} в процентах должен быть от 0 до 100.");
        if (type != "Percent" && value < 0)
            throw new DesktopApiException("validation_failed", $"{caption} не может быть отрицательным.");
    }
}
