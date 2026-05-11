namespace TradingHallERP.Application.Common.Exceptions;

public sealed class UnauthorizedExceptionEx : AppException
{
    public UnauthorizedExceptionEx(string code, string message)
        : base(code, message, 401)
    {
    }
}
