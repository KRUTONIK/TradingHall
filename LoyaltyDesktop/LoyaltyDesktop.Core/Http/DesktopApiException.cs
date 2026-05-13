
namespace LoyaltyDesktop.Core.Http;

public sealed class DesktopApiException : Exception
{
    public DesktopApiException(string code, string message, int statusCode = 400) : base(message)
    {
        Code = code;
        StatusCode = statusCode;
    }

    public string Code { get; }
    public int StatusCode { get; }
}
