using LoyaltyServer.Application.Common.Validation;

namespace LoyaltyServer.Application.Models;

public sealed record AdjustBalanceRequest(string Phone, decimal Delta, string Reason) : IValidatableRequest
{
    public void Validate()
    {
        PhoneValidator.EnsureValid(Phone);
        if (Delta == 0)
        {
            throw new LoyaltyServer.Application.Common.Exceptions.ValidationExceptionEx("Изменение бонусного баланса не может быть нулевым.");
        }

        ValidationRules.Required(Reason, "Причина корректировки обязательна.");
    }
}
