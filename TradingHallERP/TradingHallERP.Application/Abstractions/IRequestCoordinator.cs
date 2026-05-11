namespace TradingHallERP.Application.Abstractions;

public interface IRequestCoordinator
{
    Task<T> WaitAsync<T>(string correlationId, TimeSpan timeout, CancellationToken cancellationToken = default);
    void Complete<T>(string correlationId, T payload);
    void Fail(string correlationId, string errorCode, string errorMessage);
}
