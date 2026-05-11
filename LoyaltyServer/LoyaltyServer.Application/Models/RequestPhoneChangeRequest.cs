using LoyaltyServer.Application.Common.Validation;

namespace LoyaltyServer.Application.Models;

public sealed record RequestPhoneChangeRequest(string OldPhone, string Name, string NewPhone) : IValidatableRequest
{
    public void Validate()
    {
        PhoneValidator.EnsureValid(OldPhone);
        PhoneValidator.EnsureValid(NewPhone);
        ValidationRules.Required(Name, "Имя клиента обязательно.");
    }
}
