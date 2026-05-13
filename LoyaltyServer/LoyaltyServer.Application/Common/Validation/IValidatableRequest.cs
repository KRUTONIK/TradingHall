using LoyaltyServer.Application.Common.Exceptions;

namespace LoyaltyServer.Application.Common.Validation;

public interface IValidatableRequest
{
    void Validate();
}
