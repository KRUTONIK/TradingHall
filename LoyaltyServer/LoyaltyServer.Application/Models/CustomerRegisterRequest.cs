using LoyaltyServer.Application.Common.Validation;

namespace LoyaltyServer.Application.Models;

public sealed record CustomerRegisterRequest(string Phone, string Name) : IValidatableRequest
{
    public void Validate()
    {
        PhoneValidator.EnsureValid(Phone);
        ValidationRules.Required(Name, "Имя клиента обязательно.");
    }
}
