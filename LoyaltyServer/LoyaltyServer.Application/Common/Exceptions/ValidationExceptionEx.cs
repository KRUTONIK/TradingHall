namespace LoyaltyServer.Application.Common.Exceptions;

public sealed class ValidationExceptionEx : AppException
{
    public ValidationExceptionEx(string message)
        : base("validation_failed", message, 400)
    {
    }
}
