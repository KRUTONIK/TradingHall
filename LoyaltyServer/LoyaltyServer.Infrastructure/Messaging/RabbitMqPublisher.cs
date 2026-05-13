using System.Text;
using LoyaltyServer.Application.Abstractions;
using RabbitMQ.Client;

namespace LoyaltyServer.Infrastructure.Messaging;

public sealed class RabbitMqPublisher : IMessagePublisher
{
    private readonly RabbitMqSettings _settings;

    public RabbitMqPublisher(RabbitMqSettings settings)
    {
        _settings = settings;
    }

    public Task PublishAsync(
        string exchange,
        string routingKey,
        string messageType,
        string correlationId,
        string workstationCode,
        string payloadJson,
        CancellationToken cancellationToken = default)
    {
        var factory = new ConnectionFactory
        {
            HostName = _settings.Host,
            UserName = _settings.Username,
            Password = _settings.Password,
            DispatchConsumersAsync = true
        };

        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();

        channel.ExchangeDeclare(exchange, ExchangeType.Direct, durable: true);

        var properties = channel.CreateBasicProperties();
        properties.MessageId = Guid.NewGuid().ToString("N");
        properties.CorrelationId = correlationId;
        properties.Type = messageType;
        properties.Persistent = true;
        properties.DeliveryMode = 2;
        properties.Headers = new Dictionary<string, object>
        {
            ["message-id"] = properties.MessageId,
            ["correlation-id"] = correlationId,
            ["message-type"] = messageType,
            ["workstation-code"] = workstationCode,
            ["created-at"] = DateTime.UtcNow.ToString("O")
        };

        channel.BasicPublish(exchange, routingKey, properties, Encoding.UTF8.GetBytes(payloadJson));
        return Task.CompletedTask;
    }
}
