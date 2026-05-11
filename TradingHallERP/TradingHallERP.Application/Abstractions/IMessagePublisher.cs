namespace TradingHallERP.Application.Abstractions;

public interface IMessagePublisher
{
    Task PublishAsync(
        string exchange,
        string routingKey,
        string messageType,
        string correlationId,
        string workstationCode,
        string payloadJson,
        CancellationToken cancellationToken = default);
}
