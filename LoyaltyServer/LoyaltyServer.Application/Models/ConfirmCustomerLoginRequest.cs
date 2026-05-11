using LoyaltyServer.Application.Common.Validation;

namespace LoyaltyServer.Application.Models;

public sealed record ConfirmCustomerLoginRequest(string Phone, string Code) : IValidatableRequest
{
    public void Validate()
    {
        PhoneValidator.EnsureValid(Phone);
        ValidationRules.Required(Code, "SMS-код обязателен.");
    }
}
