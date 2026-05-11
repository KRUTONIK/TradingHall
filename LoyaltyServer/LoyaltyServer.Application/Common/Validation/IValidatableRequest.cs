using LoyaltyServer.Application.Common.Exceptions;

namespace LoyaltyServer.Application.Common.Validation;

public interface IValidatableRequest
{
    void Validate();
}

public static class ValidatableRequestExtensions
{
    public static void EnsureValid(this IValidatableRequest? request)
    {
        if (request is null)
        {
            throw new ValidationExceptionEx("Тело запроса обязательно.");
        }

        request.Validate();
    }
}
