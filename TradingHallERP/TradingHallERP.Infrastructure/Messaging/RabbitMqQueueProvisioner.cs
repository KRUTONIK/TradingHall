using TradingHallERP.Application.Abstractions;
using RabbitMQ.Client;

namespace TradingHallERP.Infrastructure.Messaging;

public sealed class RabbitMqQueueProvisioner : IQueueProvisioner
{
    private readonly RabbitMqSettings _settings;

    public RabbitMqQueueProvisioner(RabbitMqSettings settings)
    {
        _settings = settings;
    }

    public Task EnsureWorkstationQueueAsync(string workstationCode, CancellationToken cancellationToken = default)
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

        channel.ExchangeDeclare("erp.loyalty.commands", ExchangeType.Direct, durable: true);
        channel.QueueDeclare("loyalty.commands", durable: true, exclusive: false, autoDelete: false);
        channel.QueueBind("loyalty.commands", "erp.loyalty.commands", "loyalty.commands");

        channel.ExchangeDeclare("erp.desktop.receipts", ExchangeType.Direct, durable: true);
        channel.QueueDeclare($"desktop.receipts.{workstationCode}", durable: true, exclusive: false, autoDelete: false);
        channel.QueueBind($"desktop.receipts.{workstationCode}", "erp.desktop.receipts", $"desktop.{workstationCode}");

        channel.ExchangeDeclare("desktop.cashdesk.calculations", ExchangeType.Direct, durable: true);
        channel.QueueDeclare("erp.desktop.calculations", durable: true, exclusive: false, autoDelete: false);
        channel.QueueBind("erp.desktop.calculations", "desktop.cashdesk.calculations", "cashdesk.calculations");

        return Task.CompletedTask;
    }

    public Task EnsureErpEventQueueAsync(CancellationToken cancellationToken = default)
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

        channel.ExchangeDeclare("erp.loyalty.commands", ExchangeType.Direct, durable: true);
        channel.QueueDeclare("loyalty.commands", durable: true, exclusive: false, autoDelete: false);
        channel.QueueBind("loyalty.commands", "erp.loyalty.commands", "loyalty.commands");

        channel.ExchangeDeclare("loyalty.erp.events", ExchangeType.Direct, durable: true);
        channel.QueueDeclare("erp.loyalty.events", durable: true, exclusive: false, autoDelete: false);
        channel.QueueBind("erp.loyalty.events", "loyalty.erp.events", "loyalty.calculated");
        channel.QueueBind("erp.loyalty.events", "loyalty.erp.events", "loyalty.confirmed");
        channel.QueueBind("erp.loyalty.events", "loyalty.erp.events", "loyalty.rolledback");
        channel.QueueBind("erp.loyalty.events", "loyalty.erp.events", "loyalty.failed");
        channel.ExchangeDeclare("erp.cashdesk.receipts", ExchangeType.Direct, durable: true);
        channel.ExchangeDeclare("erp.desktop.receipts", ExchangeType.Direct, durable: true);
        channel.ExchangeDeclare("desktop.cashdesk.calculations", ExchangeType.Direct, durable: true);
        channel.QueueDeclare("erp.desktop.calculations", durable: true, exclusive: false, autoDelete: false);

        return Task.CompletedTask;
    }
}
