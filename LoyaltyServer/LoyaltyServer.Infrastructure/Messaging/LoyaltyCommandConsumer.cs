using LoyaltyServer.Infrastructure.Workstation;
using LoyaltyServer.Domain.Entities;
using System.Text;
using System.Text.Json;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace LoyaltyServer.Infrastructure.Messaging;

public sealed class LoyaltyCommandConsumer : BackgroundService
{
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly RabbitMqSettings _settings;
    private readonly WorkstationCodeProvider _workstationCodeProvider;
    private readonly ILogger<LoyaltyCommandConsumer> _logger;

    public LoyaltyCommandConsumer(
        IServiceScopeFactory serviceScopeFactory,
        RabbitMqSettings settings,
        WorkstationCodeProvider workstationCodeProvider,
        ILogger<LoyaltyCommandConsumer> logger)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _settings = settings;
        _workstationCodeProvider = workstationCodeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var queueName = $"loyalty.commands.{_workstationCodeProvider.GetWorkstationCode()}";

        while (!stoppingToken.IsCancellationRequested)
        {
            try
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
                channel.QueueDeclare(queueName, durable: true, exclusive: false, autoDelete: false);
                channel.QueueBind(queueName, "erp.loyalty.commands", $"loyalty.{_workstationCodeProvider.GetWorkstationCode()}");

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.Received += async (_, args) =>
                {
                    await HandleAsync(args, stoppingToken);
                    channel.BasicAck(args.DeliveryTag, false);
                };

                channel.BasicConsume(queueName, autoAck: false, consumer: consumer);

                while (!stoppingToken.IsCancellationRequested && connection.IsOpen)
                {
                    await Task.Delay(1000, stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Loyalty consumer restart after RabbitMQ error.");
                await Task.Delay(3000, stoppingToken);
            }
        }
    }

    private async Task HandleAsync(BasicDeliverEventArgs args, CancellationToken cancellationToken)
    {
        var messageId = args.BasicProperties.MessageId ?? Guid.NewGuid().ToString("N");
        var correlationId = args.BasicProperties.CorrelationId ?? string.Empty;
        var messageType = args.BasicProperties.Type ?? string.Empty;
        var json = Encoding.UTF8.GetString(args.Body.ToArray());

        using var scope = _serviceScopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Persistence.LoyaltyDbContext>();

        if (await dbContext.InboxMessages.AnyAsync(x => x.MessageId == messageId, cancellationToken))
        {
            return;
        }

        dbContext.InboxMessages.Add(new InboxMessage
        {
            Id = Guid.NewGuid(),
            MessageId = messageId,
            MessageType = messageType,
            ProcessedAt = DateTime.UtcNow
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        var workflowService = scope.ServiceProvider.GetRequiredService<LoyaltyWorkflowService>();

        switch (messageType)
        {
            case "CalculateLoyaltyCommand":
                await workflowService.HandleCalculateAsync(correlationId, JsonSerializer.Deserialize<CalculateLoyaltyCommand>(json)!, cancellationToken);
                break;
            case "ConfirmReceiptCommand":
                await workflowService.HandleConfirmAsync(correlationId, JsonSerializer.Deserialize<ConfirmReceiptCommand>(json)!, cancellationToken);
                break;
            case "RollbackReceiptCommand":
                await workflowService.HandleRollbackAsync(correlationId, JsonSerializer.Deserialize<RollbackReceiptCommand>(json)!, cancellationToken);
                break;
        }
    }
}
