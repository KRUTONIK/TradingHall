using LoyaltyServer.Application.Common.Validation;

namespace LoyaltyServer.Application.Models;

public sealed record CustomerLoginRequest(string Phone) : IValidatableRequest
{
    public void Validate() => PhoneValidator.EnsureValid(Phone);
}
