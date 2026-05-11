using LoyaltyServer.Application.Common.Validation;

namespace LoyaltyServer.Application.Models;

public sealed record CalculateLoyaltyCommand(
    int ReceiptId,
    int CashierId,
    string DeviceCode,
    string? CustomerPhone,
    decimal InitialAmount,
    string? CouponCode,
    decimal RequestedBonuses,
    string WorkstationCode,
    IReadOnlyCollection<SaleItemDto> Items) : IValidatableRequest
{
    public void Validate()
    {
        ValidationRules.Positive(ReceiptId, "Идентификатор чека обязателен.");
        ValidationRules.Positive(CashierId, "Идентификатор кассира обязателен.");
        ValidationRules.Required(DeviceCode, "Код устройства обязателен.");
        ValidationRules.Required(WorkstationCode, "Код рабочего места обязателен.");
        ValidationRules.Required(CustomerPhone, "Телефон клиента обязателен для расчёта лояльности.");
        PhoneValidator.EnsureValid(CustomerPhone!);
        ValidationRules.Positive(InitialAmount, "Сумма чека должна быть больше нуля.");
        ValidationRules.NonNegative(RequestedBonuses, "Количество бонусов к списанию не может быть отрицательным.");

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
