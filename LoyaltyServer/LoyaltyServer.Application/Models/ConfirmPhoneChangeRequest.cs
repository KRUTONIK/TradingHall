using LoyaltyServer.Application.Common.Validation;

namespace LoyaltyServer.Application.Models;

public sealed record ConfirmPhoneChangeRequest(string OldPhone, string Name, string NewPhone, string Code) : IValidatableRequest
{
    public void Validate()
    {
        PhoneValidator.EnsureValid(OldPhone);
        PhoneValidator.EnsureValid(NewPhone);
        ValidationRules.Required(Name, "Имя клиента обязательно.");
        ValidationRules.Required(Code, "SMS-код обязателен.");
    }
}
