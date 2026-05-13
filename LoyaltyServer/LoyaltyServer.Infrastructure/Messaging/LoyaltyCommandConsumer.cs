using System.Text;
using System.Text.Json;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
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
    private readonly ILogger<LoyaltyCommandConsumer> _logger;

    public LoyaltyCommandConsumer(
        IServiceScopeFactory serviceScopeFactory,
        RabbitMqSettings settings,
        ILogger<LoyaltyCommandConsumer> logger)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _settings = settings;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        const string queueName = "loyalty.commands";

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
                channel.QueueBind(queueName, "erp.loyalty.commands", "loyalty.commands");
                channel.BasicQos(prefetchSize: 0, prefetchCount: 1, global: false);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.Received += async (_, args) =>
                {
                    try
                    {
                        await HandleAsync(args, stoppingToken);
                        channel.BasicAck(args.DeliveryTag, false);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        channel.BasicNack(args.DeliveryTag, false, requeue: true);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to process Loyalty command. Message will be requeued.");
                        channel.BasicNack(args.DeliveryTag, false, requeue: true);
                    }
                };

                channel.BasicConsume(queueName, autoAck: false, consumer: consumer);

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
        var inboxMessage = await UpsertProcessingInboxMessageAsync(dbContext, messageId, messageType, cancellationToken);
        if (inboxMessage.Status == "Processed")
        {
            return;
        }

        try
        {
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
                default:
                    throw new InvalidOperationException($"Unsupported Loyalty command type '{messageType}'.");
            }

            inboxMessage.Status = "Processed";
            inboxMessage.ProcessedAt = DateTime.UtcNow;
            inboxMessage.LastError = null;
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            inboxMessage.Status = "Failed";
            inboxMessage.LastError = ex.Message;
            await dbContext.SaveChangesAsync(cancellationToken);
            throw;
        }
    }

    private static async Task<InboxMessage> UpsertProcessingInboxMessageAsync(
        Persistence.LoyaltyDbContext dbContext,
        string messageId,
        string messageType,
        CancellationToken cancellationToken)
    {
        var inboxMessage = await dbContext.InboxMessages.FirstOrDefaultAsync(x => x.MessageId == messageId, cancellationToken);
        if (inboxMessage is null)
        {
            inboxMessage = new InboxMessage
            {
                Id = Guid.NewGuid(),
                MessageId = messageId,
                MessageType = messageType,
                Status = "Processing",
                Attempts = 1,
                ReceivedAt = DateTime.UtcNow
            };
            dbContext.InboxMessages.Add(inboxMessage);
        }
        else if (inboxMessage.Status != "Processed")
        {
            inboxMessage.Status = "Processing";
            inboxMessage.MessageType = messageType;
            inboxMessage.Attempts++;
            inboxMessage.LastError = null;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return inboxMessage;
    }
}
