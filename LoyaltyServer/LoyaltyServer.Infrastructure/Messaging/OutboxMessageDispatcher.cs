using LoyaltyServer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LoyaltyServer.Infrastructure.Messaging;

public sealed class OutboxMessageDispatcher : BackgroundService
{
    private const int BatchSize = 20;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly ILogger<OutboxMessageDispatcher> _logger;

    public OutboxMessageDispatcher(IServiceScopeFactory serviceScopeFactory, ILogger<OutboxMessageDispatcher> logger)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await DispatchPendingAsync(stoppingToken);
                await Task.Delay(1000, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Outbox dispatcher retry after error.");
                await Task.Delay(3000, stoppingToken);
            }
        }
    }

    private async Task DispatchPendingAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceScopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<LoyaltyDbContext>();
        var rabbitPublisher = scope.ServiceProvider.GetRequiredService<RabbitMqPublisher>();

        var messages = await dbContext.OutboxMessages
            .Where(x => x.Status == "Pending" || x.Status == "Failed")
            .OrderBy(x => x.CreatedAt)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var message in messages)
        {
            try
            {
                message.Status = "Processing";
                message.Attempts++;
                message.LastError = null;
                await dbContext.SaveChangesAsync(cancellationToken);

                await rabbitPublisher.PublishAsync(
                    message.Exchange,
                    message.RoutingKey,
                    message.MessageType,
                    message.CorrelationId,
                    message.WorkstationCode,
                    message.PayloadJson,
                    cancellationToken);

                message.Status = "Sent";
                message.ProcessedAt = DateTime.UtcNow;
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                message.Status = "Failed";
                message.LastError = ex.Message;
                await dbContext.SaveChangesAsync(cancellationToken);
                _logger.LogWarning(ex, "Failed to dispatch Loyalty outbox message {MessageId}.", message.Id);
            }
        }
    }
}
