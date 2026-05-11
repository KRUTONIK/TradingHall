using System.Text;
using System.Text.Json;
using CashDeskServer.Api.Models.Messaging;
using CashDeskServer.Api.Workstation;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace CashDeskServer.Api.Services.Messaging;

public sealed class RabbitMqReceiptUpdateConsumer : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqOptions _options;
    private readonly WorkstationCodeProvider _workstationCodeProvider;
    private readonly ILogger<RabbitMqReceiptUpdateConsumer> _logger;

    public RabbitMqReceiptUpdateConsumer(
        IServiceScopeFactory scopeFactory,
        IOptions<RabbitMqOptions> options,
        WorkstationCodeProvider workstationCodeProvider,
        ILogger<RabbitMqReceiptUpdateConsumer> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _workstationCodeProvider = workstationCodeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var workstationCode = _workstationCodeProvider.GetWorkstationCode();
                var queueName = string.IsNullOrWhiteSpace(_options.ReceiptUpdatesQueue)
                    ? $"cashdesk.receipt-updates.{workstationCode}"
                    : _options.ReceiptUpdatesQueue;

                var factory = new ConnectionFactory
                {
                    HostName = _options.Host,
                    UserName = _options.Username,
                    Password = _options.Password,
                    DispatchConsumersAsync = true
                };

                using var connection = factory.CreateConnection();
                using var channel = connection.CreateModel();

                channel.ExchangeDeclare(_options.ReceiptUpdatesExchange, ExchangeType.Direct, durable: true);
                channel.QueueDeclare(queueName, durable: true, exclusive: false, autoDelete: false);
                channel.QueueBind(queueName, _options.ReceiptUpdatesExchange, _options.ReceiptUpdatesRoutingKey);
                channel.QueueBind(queueName, _options.ReceiptUpdatesExchange, $"receipt.updated.{workstationCode}");

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.Received += async (_, args) =>
                {
                    var handled = await HandleAsync(args, stoppingToken);
                    if (handled)
                    {
                        channel.BasicAck(args.DeliveryTag, multiple: false);
                    }
                    else
                    {
                        channel.BasicNack(args.DeliveryTag, multiple: false, requeue: true);
                    }
                };

                channel.BasicConsume(queueName, autoAck: false, consumer: consumer);
                _logger.LogInformation("Касса слушает обновления чеков из ERP через RabbitMQ.");

                while (!stoppingToken.IsCancellationRequested && connection.IsOpen)
                {
                    await Task.Delay(1000, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не получилось прочитать события чеков из RabbitMQ. Повторим позже.");
                await Task.Delay(3000, stoppingToken);
            }
        }
    }

    private async Task<bool> HandleAsync(BasicDeliverEventArgs args, CancellationToken cancellationToken)
    {
        var json = Encoding.UTF8.GetString(args.Body.ToArray());
        var receiptEvent = JsonSerializer.Deserialize<ErpReceiptUpdatedEvent>(json, JsonOptions);
        if (receiptEvent is null)
        {
            _logger.LogWarning("Пришло пустое событие обновления чека.");
            return true;
        }

        if (string.IsNullOrWhiteSpace(receiptEvent.MessageId))
        {
            receiptEvent = receiptEvent with
            {
                MessageId = args.BasicProperties.MessageId ?? Guid.NewGuid().ToString("N")
            };
        }

        if (string.IsNullOrWhiteSpace(receiptEvent.CorrelationId)
            && !string.IsNullOrWhiteSpace(args.BasicProperties.CorrelationId))
        {
            receiptEvent = receiptEvent with { CorrelationId = args.BasicProperties.CorrelationId };
        }

        _logger.LogInformation(
            "Получено событие по чеку из RabbitMQ: messageId={MessageId}, messageType={MessageType}, correlationId={CorrelationId}, receiptId={ReceiptId}, status={Status}, body={Body}",
            receiptEvent.MessageId,
            args.BasicProperties.Type ?? "-",
            receiptEvent.CorrelationId,
            receiptEvent.ReceiptId,
            receiptEvent.Status,
            json);

        using var scope = _scopeFactory.CreateScope();
        var processor = scope.ServiceProvider.GetRequiredService<IReceiptUpdateProcessor>();
        var result = await processor.ProcessAsync(receiptEvent, cancellationToken);
        return result.IsProcessed || result.IsDuplicate || !result.ShouldRetry;
    }
}
