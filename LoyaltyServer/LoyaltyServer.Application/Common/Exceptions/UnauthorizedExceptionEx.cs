namespace LoyaltyServer.Application.Common.Exceptions;

public sealed class UnauthorizedExceptionEx : AppException
{
    public UnauthorizedExceptionEx(string message)
        : base("unauthorized", message, 401)
    {
    }
}
