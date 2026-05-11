using LoyaltyServer.Application.Common.Validation;

namespace LoyaltyServer.Application.Models;

public sealed record DesktopCalculateReceiptRequest(
    string DeviceCode,
    string? CustomerPhone,
    decimal InitialAmount,
    string? CouponCode,
    decimal RequestedBonuses,
    string WorkstationCode,
    IReadOnlyCollection<SaleItemDto> Items,
    string? CorrelationId = null) : IValidatableRequest
{
    public void Validate()
    {
        ValidationRules.Required(DeviceCode, "Код устройства обязателен.");
        ValidationRules.Required(WorkstationCode, "Код рабочего места обязателен.");
        ValidationRules.Positive(InitialAmount, "Сумма чека должна быть больше нуля.");
        ValidationRules.NonNegative(RequestedBonuses, "Количество бонусов к списанию не может быть отрицательным.");

        if (!string.IsNullOrWhiteSpace(CustomerPhone))
        {
            PhoneValidator.EnsureValid(CustomerPhone.Trim());
        }

        if (Items is null || Items.Count == 0)
        {
            throw new LoyaltyServer.Application.Common.Exceptions.ValidationExceptionEx("В чеке должна быть хотя бы одна позиция.");
        }

        foreach (var item in Items)
        {
            item.Validate();
        }

        var itemsTotal = Items.Sum(x => x.Quantity * x.Price);
        if (Math.Abs(itemsTotal - InitialAmount) > 0.01m)
        {
            throw new LoyaltyServer.Application.Common.Exceptions.ValidationExceptionEx("Сумма чека не совпадает с суммой товарных позиций.");
        }
    }
}
