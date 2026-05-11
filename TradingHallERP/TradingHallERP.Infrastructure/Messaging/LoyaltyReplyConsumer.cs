using TradingHallERP.Domain.Entities;
using System.Text;
using System.Text.Json;
using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TradingHallERP.Infrastructure.Messaging;

public sealed class LoyaltyReplyConsumer : BackgroundService
{
    private const string CashDeskReceiptExchange = "erp.cashdesk.receipts";

    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly RabbitMqSettings _settings;
    private readonly IRequestCoordinator _requestCoordinator;
    private readonly IMessagePublisher _messagePublisher;
    private readonly ILogger<LoyaltyReplyConsumer> _logger;

    public LoyaltyReplyConsumer(
        IServiceScopeFactory serviceScopeFactory,
        RabbitMqSettings settings,
        IRequestCoordinator requestCoordinator,
        IMessagePublisher messagePublisher,
        ILogger<LoyaltyReplyConsumer> logger)
    {
        _serviceScopeFactory = serviceScopeFactory;
        _settings = settings;
        _requestCoordinator = requestCoordinator;
        _messagePublisher = messagePublisher;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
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
                channel.ExchangeDeclare("loyalty.erp.events", ExchangeType.Direct, durable: true);
                channel.QueueDeclare("erp.loyalty.events", durable: true, exclusive: false, autoDelete: false);
                channel.QueueBind("erp.loyalty.events", "loyalty.erp.events", "loyalty.calculated");
                channel.QueueBind("erp.loyalty.events", "loyalty.erp.events", "loyalty.confirmed");
                channel.QueueBind("erp.loyalty.events", "loyalty.erp.events", "loyalty.rolledback");
                channel.QueueBind("erp.loyalty.events", "loyalty.erp.events", "loyalty.failed");

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.Received += async (_, args) =>
                {
                    await HandleAsync(args, stoppingToken);
                    channel.BasicAck(args.DeliveryTag, false);
                };

                channel.BasicConsume("erp.loyalty.events", autoAck: false, consumer: consumer);

                while (!stoppingToken.IsCancellationRequested && connection.IsOpen)
                {
                    await Task.Delay(1000, stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "ERP consumer restart after RabbitMQ error.");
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
        var dbContext = scope.ServiceProvider.GetRequiredService<TradingHallERP.Infrastructure.Persistence.ErpDbContext>();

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

        switch (messageType)
        {
            case "LoyaltyCalculatedEvent":
                var calculated = JsonSerializer.Deserialize<CalculateReceiptResult>(json)!;
                var receipt = await dbContext.Receipts.FirstAsync(x => x.Id == calculated.ReceiptId, cancellationToken);
                receipt.Status = calculated.Status;
                receipt.FinalAmount = calculated.FinalAmount;
                receipt.TerminalInfoJson = JsonSerializer.Serialize(calculated.TerminalInfo);
                receipt.CouponPrintJson = JsonSerializer.Serialize(calculated.CouponPrint);
                receipt.UpdatedAt = DateTime.UtcNow;

                var calcWorkflow = await dbContext.ReceiptWorkflowStates.FirstAsync(x => x.ReceiptId == calculated.ReceiptId, cancellationToken);
                calcWorkflow.State = calculated.Status;
                calcWorkflow.LastError = null;
                calcWorkflow.UpdatedAt = DateTime.UtcNow;

                await dbContext.SaveChangesAsync(cancellationToken);
                _requestCoordinator.Complete(correlationId, calculated);
                if (ShouldPublishCashDeskUpdate(calcWorkflow.CorrelationId))
                {
                    await PublishReceiptUpdatedAsync(
                        messageId,
                        calcWorkflow.CorrelationId,
                        receipt.Id,
                        calcWorkflow.WorkstationCode,
                        calculated.Status,
                        receipt.InitialAmount,
                        calculated.FinalAmount,
                        calculated.SpentBonuses,
                        calculated.EarnedBonuses,
                        calculated.DiscountAmount,
                        calculated.TerminalInfo,
                        calculated.CouponPrint,
                        calculated.AppliedOfferIds,
                        null,
                        cancellationToken);
                }
                else
                {
                    _logger.LogInformation(
                        "Расчёт receiptId={ReceiptId} относится к обычному /api/sales/calculate и не публикуется напрямую в CashDesk. CorrelationId={CorrelationId}. Для кассового сценария обновление публикует desktop bridge.",
                        receipt.Id,
                        calcWorkflow.CorrelationId);
                }
                break;

            case "ReceiptConfirmedEvent":
                var confirmed = JsonSerializer.Deserialize<WorkflowResult>(json)!;
                var confirmedReceipt = await dbContext.Receipts.FirstAsync(x => x.Id == confirmed.ReceiptId, cancellationToken);
                confirmedReceipt.Status = confirmed.Status;
                confirmedReceipt.CouponPrintJson = JsonSerializer.Serialize(confirmed.CouponsToPrint);
                confirmedReceipt.UpdatedAt = DateTime.UtcNow;

                var confirmWorkflow = await dbContext.ReceiptWorkflowStates.FirstAsync(x => x.ReceiptId == confirmed.ReceiptId, cancellationToken);
                confirmWorkflow.State = confirmed.Status;
                confirmWorkflow.LastError = null;
                confirmWorkflow.UpdatedAt = DateTime.UtcNow;

                await dbContext.SaveChangesAsync(cancellationToken);
                _requestCoordinator.Complete(correlationId, confirmed);
                await PublishReceiptUpdatedAsync(
                    messageId,
                    correlationId,
                    confirmedReceipt.Id,
                    confirmWorkflow.WorkstationCode,
                    confirmed.Status,
                    confirmedReceipt.InitialAmount,
                    confirmedReceipt.FinalAmount,
                    0m,
                    0m,
                    0m,
                    null,
                    confirmed.CouponPrint,
                    Array.Empty<int>(),
                    null,
                    cancellationToken);
                break;

            case "ReceiptRolledBackEvent":
                var rolled = JsonSerializer.Deserialize<WorkflowResult>(json)!;
                var rolledReceipt = await dbContext.Receipts.FirstAsync(x => x.Id == rolled.ReceiptId, cancellationToken);
                rolledReceipt.Status = rolled.Status;
                rolledReceipt.FinalAmount = rolledReceipt.InitialAmount;
                rolledReceipt.RequestedBonuses = 0m;
                rolledReceipt.TerminalInfoJson = null;
                rolledReceipt.CouponPrintJson = null;
                rolledReceipt.UpdatedAt = DateTime.UtcNow;

                var rollbackWorkflow = await dbContext.ReceiptWorkflowStates.FirstAsync(x => x.ReceiptId == rolled.ReceiptId, cancellationToken);
                rollbackWorkflow.State = rolled.Status;
                rollbackWorkflow.LastError = null;
                rollbackWorkflow.UpdatedAt = DateTime.UtcNow;

                await dbContext.SaveChangesAsync(cancellationToken);
                _requestCoordinator.Complete(correlationId, rolled);
                await PublishReceiptUpdatedAsync(
                    messageId,
                    correlationId,
                    rolledReceipt.Id,
                    rollbackWorkflow.WorkstationCode,
                    rolled.Status,
                    rolledReceipt.InitialAmount,
                    rolledReceipt.FinalAmount,
                    0m,
                    0m,
                    0m,
                    null,
                    null,
                    Array.Empty<int>(),
                    null,
                    cancellationToken);
                break;

            case "LoyaltyFailedEvent":
                var failed = JsonSerializer.Deserialize<LoyaltyFailedEvent>(json)!;
                var failedReceipt = await dbContext.Receipts.FirstAsync(x => x.Id == failed.ReceiptId, cancellationToken);
                failedReceipt.Status = "Failed";
                failedReceipt.UpdatedAt = DateTime.UtcNow;

                var failedWorkflow = await dbContext.ReceiptWorkflowStates.FirstAsync(x => x.ReceiptId == failed.ReceiptId, cancellationToken);
                failedWorkflow.State = "Failed";
                failedWorkflow.LastError = failed.ErrorMessage;
                failedWorkflow.UpdatedAt = DateTime.UtcNow;

                await dbContext.SaveChangesAsync(cancellationToken);
                _requestCoordinator.Fail(correlationId, failed.ErrorCode, failed.ErrorMessage);
                if (ShouldPublishCashDeskUpdate(failedWorkflow.CorrelationId))
                {
                    await PublishReceiptUpdatedAsync(
                        messageId,
                        failedWorkflow.CorrelationId,
                        failedReceipt.Id,
                        failedWorkflow.WorkstationCode,
                        "Failed",
                        failedReceipt.InitialAmount,
                        failedReceipt.FinalAmount,
                        0m,
                        0m,
                        0m,
                        null,
                        null,
                        Array.Empty<int>(),
                        failed.ErrorMessage,
                        cancellationToken);
                }
                else
                {
                    _logger.LogInformation(
                        "Ошибка расчёта receiptId={ReceiptId} относится к обычному /api/sales/calculate и не публикуется напрямую в CashDesk. CorrelationId={CorrelationId}",
                        failedReceipt.Id,
                        failedWorkflow.CorrelationId);
                }
                break;
        }
    }

    private static bool ShouldPublishCashDeskUpdate(string? correlationId)
    {
        return !string.IsNullOrWhiteSpace(correlationId)
            && correlationId.StartsWith("cashdesk-", StringComparison.OrdinalIgnoreCase)
            && !correlationId.StartsWith("cashdesk-legacy-", StringComparison.OrdinalIgnoreCase);
    }

    private Task PublishReceiptUpdatedAsync(
        string sourceMessageId,
        string correlationId,
        int receiptId,
        string workstationCode,
        string status,
        decimal initialAmount,
        decimal finalAmount,
        decimal spentBonuses,
        decimal earnedBonuses,
        decimal discountAmount,
        TerminalInfoDto? terminalInfo,
        CouponPrintDto? couponPrint,
        IReadOnlyCollection<int>? appliedOfferIds,
        string? errorMessage,
        CancellationToken cancellationToken)
    {
        var updateEvent = new CashDeskReceiptUpdatedEvent(
            $"cashdesk-{sourceMessageId}",
            correlationId,
            receiptId,
            workstationCode,
            status,
            DateTime.UtcNow,
            initialAmount,
            finalAmount,
            spentBonuses,
            earnedBonuses,
            discountAmount,
            terminalInfo,
            couponPrint,
            appliedOfferIds,
            errorMessage);

        return _messagePublisher.PublishAsync(
            CashDeskReceiptExchange,
            $"receipt.updated.{workstationCode}",
            "CashDeskReceiptUpdatedEvent",
            correlationId,
            workstationCode,
            JsonSerializer.Serialize(updateEvent),
            cancellationToken);
    }
}
