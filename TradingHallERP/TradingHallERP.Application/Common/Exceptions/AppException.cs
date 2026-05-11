namespace TradingHallERP.Application.Common.Exceptions;

public class AppException : Exception
{
    public AppException(string code, string message, int statusCode, Dictionary<string, object?>? details = null)
        : base(message)
    {
        Code = code;
        StatusCode = statusCode;
        Details = details;
    }

    public string Code { get; }
    public int StatusCode { get; }
    public Dictionary<string, object?>? Details { get; }
}
