namespace CashDeskDesktop.App.Api;

public sealed class ApiException : Exception
{
    public ApiException(
        string message,
        int? statusCode = null,
        Exception? innerException = null,
        string? details = null,
        string? endpoint = null,
        string? responseBody = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        Details = details;
        Endpoint = endpoint;
        ResponseBody = responseBody;
    }

    public int? StatusCode { get; }
    public string? Details { get; }
    public string? Endpoint { get; }
    public string? ResponseBody { get; }
}
