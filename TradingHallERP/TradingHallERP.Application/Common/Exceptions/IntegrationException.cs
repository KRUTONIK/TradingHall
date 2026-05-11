namespace TradingHallERP.Application.Common.Exceptions;

public sealed class IntegrationException : AppException
{
    public IntegrationException(
        string code,
        string message,
        int statusCode = 502,
        Dictionary<string, object?>? details = null)
        : base(code, message, statusCode, details)
    {
    }
}
