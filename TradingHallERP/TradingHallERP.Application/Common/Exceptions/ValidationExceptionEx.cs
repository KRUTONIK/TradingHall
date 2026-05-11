namespace TradingHallERP.Application.Common.Exceptions;

public sealed class ValidationExceptionEx : AppException
{
    public ValidationExceptionEx(string message, Dictionary<string, object?>? details = null)
        : base("validation_failed", message, 400, details)
    {
    }
}
