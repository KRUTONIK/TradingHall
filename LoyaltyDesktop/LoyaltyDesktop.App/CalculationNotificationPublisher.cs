using System.Text;
using System.Text.Json;
using LoyaltyDesktop.Core;
using RabbitMQ.Client;

namespace LoyaltyDesktop.App;

public sealed class CalculationNotificationPublisher
{
    private readonly DesktopClientOptions _options;

    public CalculationNotificationPublisher(DesktopClientOptions options)
    {
        _options = options;
    }

    public Task PublishAsync(PendingPurchaseModel purchase, PurchaseLoyaltyResultModel result, CancellationToken cancellationToken)
    {
        var payload = new CashDeskCalculationNotification(
            purchase.ReceiptId,
            result.ReceiptId,
            purchase.WorkstationCode,
            purchase.DeviceCode,
            purchase.InitialAmount,
            result.FinalAmount,
            result.DiscountAmount,
            result.SpentBonuses,
            result.EarnedBonuses,
            purchase.Items,
            result.AppliedOfferIds,
            result.CouponPrint,
            result.TerminalInfo,
            DateTime.UtcNow);

        return Task.Run(() => PublishCore(payload), cancellationToken);
    }

    private void PublishCore(CashDeskCalculationNotification payload)
    {
        var factory = new ConnectionFactory
        {
            HostName = _options.RabbitMqHost,
            UserName = _options.RabbitMqUsername,
            Password = _options.RabbitMqPassword,
            DispatchConsumersAsync = true
        };

        using var connection = factory.CreateConnection();
        using var channel = connection.CreateModel();
        channel.ExchangeDeclare(_options.CalculationExchange, ExchangeType.Direct, durable: true, autoDelete: false);
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));
        var props = channel.CreateBasicProperties();
        props.Persistent = true;
        props.Type = nameof(CashDeskCalculationNotification);
        channel.BasicPublish(_options.CalculationExchange, _options.GetCalculationRoutingKey(), props, body);
    }
}

public sealed record CashDeskCalculationNotification(
    int ClientReceiptId,
    int ErpReceiptId,
    string WorkstationCode,
    string DeviceCode,
    decimal InitialAmount,
    decimal FinalAmount,
    decimal DiscountAmount,
    decimal SpentBonuses,
    decimal EarnedBonuses,
    IReadOnlyCollection<PurchaseItemInput> Items,
    IReadOnlyCollection<int> AppliedOfferIds,
    CouponModel? CouponPrint,
    TerminalInfoModel? TerminalInfo,
    DateTime CreatedAtUtc);
