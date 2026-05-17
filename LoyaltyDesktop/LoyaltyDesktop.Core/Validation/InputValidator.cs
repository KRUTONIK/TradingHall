using System.Text.RegularExpressions;

namespace LoyaltyDesktop.Core.Validation;

public sealed class InputValidator
{
    private static readonly Regex PhoneRegex = new(@"^\+7\d{10}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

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
        if (!string.Equals(trimmed, phone, StringComparison.Ordinal) || !PhoneRegex.IsMatch(trimmed))
            throw new DesktopApiException("validation_failed", "Телефон должен быть указан в формате +79990001122.");
    }

    public void ValidateCustomerRegistration(string phone, string name)
    {
        ValidatePhone(phone);
        ValidateRequired(name, "Имя обязательно.");
    }

    public void ValidateCustomerRecovery(string oldPhone, string name, string newPhone)
    {
        ValidatePhone(oldPhone);
        ValidatePhone(newPhone);
        ValidateRequired(name, "Имя обязательно.");
    }

    public void ValidateConfirmationCode(string code)
    {
        ValidateRequired(code, "Код подтверждения обязателен.");
    }

    public void ValidateLoyaltyCalculation(string deviceCode, decimal initialAmount, decimal requestedBonuses, IReadOnlyCollection<PurchaseItemInput> items, string? customerPhone = null, string? workstationCode = null)
    {
        ValidateRequired(deviceCode, "Нужно указать код устройства.");
        if (!string.IsNullOrWhiteSpace(workstationCode))
            ValidateRequired(workstationCode, "Нужно указать код рабочего места.");
        if (!string.IsNullOrWhiteSpace(customerPhone))
            ValidatePhone(customerPhone);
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
        ValidateRequired(reason, "Нужно указать причину ручной операции.");
    }

    public void ValidateOffer(PersonalOfferModel offer)
    {
        ValidateRequired(offer.Name, "Название акции или купона обязательно.");
        ValidatePeriod(offer.StartDate, offer.EndDate, "Дата окончания должна быть позже даты начала.");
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
            ValidateRequired(offer.Code, "Для купона нужно указать промокод.");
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
        => ValidatePeriod(from, to, "Дата окончания периода должна быть позже даты начала.");

    public void ValidateHistoryPeriod(DateTime from, DateTime to)
        => ValidatePeriod(from, to, "Дата окончания истории должна быть позже даты начала.");

    public void ValidateRequired(string? value, string message)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DesktopApiException("validation_failed", message);
    }

    private static void ValidatePeriod(DateTime from, DateTime to, string message)
    {
        if (to <= from)
            throw new DesktopApiException("validation_failed", message);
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
