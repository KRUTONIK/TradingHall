namespace CashDeskServer.Api.Clients;

public sealed class ExternalApiException : Exception
{
    public int StatusCode { get; }
    public string? Details { get; }

    public ExternalApiException(
        string message,
        int statusCode,
        Exception? innerException = null,
        string? details = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        Details = details;
    }
}
