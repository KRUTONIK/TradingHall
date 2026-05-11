using System.Text;
using System.Text.Json;
using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Models;
using TradingHallERP.Domain.Entities;
using TradingHallERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace TradingHallERP.Infrastructure.Messaging;

public sealed class DesktopCalculationConsumer : BackgroundService
{
    private const string CalculationExchange = "desktop.cashdesk.calculations";
    private const string CalculationQueue = "erp.desktop.calculations";
    private const string CashDeskReceiptExchange = "erp.cashdesk.receipts";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly RabbitMqSettings _settings;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IMessagePublisher _messagePublisher;
    private readonly ILogger<DesktopCalculationConsumer> _logger;

    public DesktopCalculationConsumer(
        RabbitMqSettings settings,
        IServiceScopeFactory serviceScopeFactory,
        IMessagePublisher messagePublisher,
        ILogger<DesktopCalculationConsumer> logger)
    {
        _settings = settings;
        _serviceScopeFactory = serviceScopeFactory;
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

                channel.ExchangeDeclare(CalculationExchange, ExchangeType.Direct, durable: true);
                channel.QueueDeclare(CalculationQueue, durable: true, exclusive: false, autoDelete: false);

                var workstationCodes = await GetWorkstationCodesAsync(stoppingToken);
                foreach (var workstationCode in workstationCodes)
                {
                    channel.QueueBind(CalculationQueue, CalculationExchange, $"cashdesk.{workstationCode}");
                }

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

                channel.BasicConsume(CalculationQueue, autoAck: false, consumer: consumer);
                _logger.LogInformation("ERP слушает расчёты из desktop-модуля лояльности.");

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
                _logger.LogWarning(ex, "ERP не смог прочитать расчёт из desktop-очереди. Повторим позже.");
                await Task.Delay(3000, stoppingToken);
            }
        }
    }

    private async Task<IReadOnlyCollection<string>> GetWorkstationCodesAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceScopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ErpDbContext>();

        return await dbContext.Workstations
            .AsNoTracking()
            .Where(x => !string.IsNullOrWhiteSpace(x.WorkstationCode))
            .Select(x => x.WorkstationCode)
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    private async Task<bool> HandleAsync(BasicDeliverEventArgs args, CancellationToken cancellationToken)
    {
        var brokerMessageId = args.BasicProperties.MessageId;
        var correlationId = args.BasicProperties.CorrelationId ?? string.Empty;
        var messageType = args.BasicProperties.Type ?? string.Empty;
        var json = Encoding.UTF8.GetString(args.Body.ToArray());

        var notification = JsonSerializer.Deserialize<DesktopCalculationNotification>(json, JsonOptions);
        if (notification is null)
        {
            _logger.LogWarning("Пришёл пустой расчёт из desktop-модуля лояльности.");
            return true;
        }

        using var scope = _serviceScopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ErpDbContext>();

        var messageId = string.IsNullOrWhiteSpace(brokerMessageId)
            ? $"desktop-calc-{notification.ClientReceiptId}-{notification.ErpReceiptId}-{notification.CreatedAtUtc.Ticks}"
            : brokerMessageId;

        if (await dbContext.InboxMessages.AnyAsync(x => x.MessageId == messageId, cancellationToken))
        {
            return true;
        }

        var workflow = await dbContext.ReceiptWorkflowStates
            .FirstOrDefaultAsync(x => x.ReceiptId == notification.ClientReceiptId, cancellationToken);
        if (workflow is null)
        {
            _logger.LogWarning(
                "Не найден workflow исходного чека для desktop-расчёта: clientReceiptId={ClientReceiptId}, erpReceiptId={ErpReceiptId}",
                notification.ClientReceiptId,
                notification.ErpReceiptId);
            return false;
        }

        var receipt = await dbContext.Receipts
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.Id == notification.ClientReceiptId, cancellationToken);
        if (receipt is null)
        {
            _logger.LogWarning(
                "Не найден исходный чек ERP для desktop-расчёта: clientReceiptId={ClientReceiptId}, erpReceiptId={ErpReceiptId}",
                notification.ClientReceiptId,
                notification.ErpReceiptId);
            return false;
        }

        var oldWorkflowState = workflow.State;
        var oldReceiptStatus = receipt.Status;
        var cashDeskStatus = NormalizeCashDeskStatus(notification.Status);
        var initialAmount = notification.InitialAmount > 0
            ? notification.InitialAmount
            : receipt.InitialAmount;
        var finalAmount = notification.FinalAmount > 0
            ? notification.FinalAmount
            : receipt.FinalAmount;

        _logger.LogInformation(
            "Получен расчёт от loyalty desktop: clientReceiptId={ClientReceiptId}, calculatedErpReceiptId={CalculatedErpReceiptId}, customerPhone={CustomerPhone}, initialAmount={InitialAmount}, finalAmount={FinalAmount}, spentBonuses={SpentBonuses}, discount={DiscountAmount}, workflowStateBefore={WorkflowStateBefore}, receiptStatusBefore={ReceiptStatusBefore}, correlationId={CorrelationId}, workstationCode={WorkstationCode}",
            notification.ClientReceiptId,
            notification.ErpReceiptId,
            notification.TerminalInfo?.CustomerPhone ?? "-",
            initialAmount,
            finalAmount,
            notification.SpentBonuses,
            notification.DiscountAmount,
            oldWorkflowState,
            oldReceiptStatus,
            workflow.CorrelationId,
            workflow.WorkstationCode);

        receipt.Status = cashDeskStatus;
        receipt.InitialAmount = initialAmount;
        receipt.FinalAmount = finalAmount;
        receipt.RequestedBonuses = notification.SpentBonuses;
        receipt.CustomerPhoneSnapshot = notification.TerminalInfo?.CustomerPhone;
        receipt.TerminalInfoJson = notification.TerminalInfo is null
            ? null
            : JsonSerializer.Serialize(notification.TerminalInfo, JsonOptions);
        receipt.CouponPrintJson = notification.CouponPrint is null
            ? null
            : JsonSerializer.Serialize(notification.CouponPrint, JsonOptions);
        receipt.UpdatedAt = DateTime.UtcNow;

        workflow.State = cashDeskStatus;
        workflow.LastError = null;
        workflow.UpdatedAt = DateTime.UtcNow;

        dbContext.InboxMessages.Add(new InboxMessage
        {
            Id = Guid.NewGuid(),
            MessageId = messageId,
            MessageType = string.IsNullOrWhiteSpace(messageType)
                ? nameof(DesktopCalculationNotification)
                : messageType,
            ProcessedAt = DateTime.UtcNow
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        var effectiveCorrelationId = string.IsNullOrWhiteSpace(workflow.CorrelationId)
            ? correlationId
            : workflow.CorrelationId;
        var effectiveReceiptId = notification.ErpReceiptId > 0
            ? notification.ErpReceiptId
            : notification.ClientReceiptId;

        var updateEvent = new CashDeskReceiptUpdatedEvent(
            $"desktop-{messageId}",
            effectiveCorrelationId,
            effectiveReceiptId,
            notification.WorkstationCode,
            cashDeskStatus,
            DateTime.UtcNow,
            initialAmount,
            finalAmount,
            notification.SpentBonuses,
            notification.EarnedBonuses,
            notification.DiscountAmount,
            notification.TerminalInfo,
            notification.CouponPrint,
            notification.AppliedOfferIds,
            null);

        _logger.LogInformation(
            "Расчёт из desktop-модуля применён: clientReceiptId={ClientReceiptId}, erpReceiptId={ErpReceiptId}, correlationId={CorrelationId}, status={Status}, finalAmount={FinalAmount}",
            notification.ClientReceiptId,
            effectiveReceiptId,
            effectiveCorrelationId,
            cashDeskStatus,
            finalAmount);

        _logger.LogInformation(
            "Публикуем обновление для CashDesk: exchange={Exchange}, routingKey={RoutingKey}, messageType={MessageType}, clientReceiptId={ClientReceiptId}, calculatedErpReceiptId={CalculatedErpReceiptId}, correlationId={CorrelationId}, status={Status}, workflowStateAfter={WorkflowStateAfter}, receiptStatusAfter={ReceiptStatusAfter}, finalAmount={FinalAmount}",
            CashDeskReceiptExchange,
            $"receipt.updated.{notification.WorkstationCode}",
            "CashDeskReceiptUpdatedEvent",
            notification.ClientReceiptId,
            notification.ErpReceiptId,
            effectiveCorrelationId,
            cashDeskStatus,
            workflow.State,
            receipt.Status,
            finalAmount);

        await _messagePublisher.PublishAsync(
            CashDeskReceiptExchange,
            $"receipt.updated.{notification.WorkstationCode}",
            "CashDeskReceiptUpdatedEvent",
            effectiveCorrelationId,
            notification.WorkstationCode,
            JsonSerializer.Serialize(updateEvent, JsonOptions),
            cancellationToken);

        return true;
    }

    private static string NormalizeCashDeskStatus(string? status)
    {
        return status switch
        {
            null or "" => "ReadyForPayment",
            "Calculated" or "LoyaltyCalculated" or "Ready" or "ReadyForPayment" => "ReadyForPayment",
            "Failed" or "LoyaltyFailed" or "Error" => "Failed",
            _ => status
        };
    }

    private sealed class DesktopCalculationNotification
    {
        public int ClientReceiptId { get; set; }
        public int ErpReceiptId { get; set; }
        public string WorkstationCode { get; set; } = string.Empty;
        public string DeviceCode { get; set; } = string.Empty;
        public decimal InitialAmount { get; set; }
        public decimal FinalAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal SpentBonuses { get; set; }
        public decimal EarnedBonuses { get; set; }
        public List<DesktopCalculationItem> Items { get; set; } = new();
        public List<int> AppliedOfferIds { get; set; } = new();
        public CouponPrintDto? CouponPrint { get; set; }
        public TerminalInfoDto? TerminalInfo { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public string Status { get; set; } = "Calculated";
    }

    private sealed class DesktopCalculationItem
    {
        public int ProductId { get; set; }
        public decimal Quantity { get; set; }
        public decimal Price { get; set; }
        public int? CategoryId { get; set; }
    }
}
