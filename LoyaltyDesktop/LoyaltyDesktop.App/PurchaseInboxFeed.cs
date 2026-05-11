using System.Text.Json;
using LoyaltyDesktop.Core;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace LoyaltyDesktop.App;

public sealed class RabbitMqPurchaseInboxFeed : IPurchaseInboxFeed
{
    private readonly DesktopClientOptions _options;
    private CancellationTokenSource? _cts;
    private Task? _backgroundTask;

    public RabbitMqPurchaseInboxFeed(DesktopClientOptions options) => _options = options;

    public event EventHandler<PendingPurchaseReceivedEventArgs>? PurchaseReceived;
    public event EventHandler<InboxStatusChangedEventArgs>? StatusChanged;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (_backgroundTask is not null)
            return Task.CompletedTask;

        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _backgroundTask = Task.Run(() => ConsumeLoopAsync(_cts.Token), CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_cts is null)
            return;

        _cts.Cancel();
        if (_backgroundTask is not null)
        {
            try
            {
                await _backgroundTask.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
            }
            catch
            {
                // ignored on shutdown
            }
        }

        _backgroundTask = null;
        _cts.Dispose();
        _cts = null;
    }

    private async Task ConsumeLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            IConnection? connection = null;
            IModel? channel = null;

            try
            {
                RaiseStatus("Подключение к очереди ERP…", connected: false);

                var factory = new ConnectionFactory
                {
                    HostName = _options.RabbitMqHost,
                    UserName = _options.RabbitMqUsername,
                    Password = _options.RabbitMqPassword,
                    AutomaticRecoveryEnabled = true,
                    NetworkRecoveryInterval = TimeSpan.FromSeconds(3)
                };

                connection = factory.CreateConnection();
                channel = connection.CreateModel();
                channel.ExchangeDeclare(_options.PurchaseInboxExchange, ExchangeType.Direct, durable: true, autoDelete: false);
                channel.QueueDeclare(_options.GetPurchaseInboxQueueName(), durable: true, exclusive: false, autoDelete: false);
                channel.QueueBind(_options.GetPurchaseInboxQueueName(), _options.PurchaseInboxExchange, _options.GetPurchaseInboxRoutingKey());

                var consumer = new EventingBasicConsumer(channel);
                consumer.Received += (_, args) =>
                {
                    try
                    {
                        var purchase = DeserializePurchase(args.Body.ToArray());
                        PurchaseReceived?.Invoke(this, new PendingPurchaseReceivedEventArgs(purchase));
                        channel.BasicAck(args.DeliveryTag, multiple: false);
                    }
                    catch (Exception ex)
                    {
                        RaiseStatus($"Ошибка обработки сообщения из очереди: {ex.Message}", connected: true);
                        channel.BasicNack(args.DeliveryTag, multiple: false, requeue: true);
                    }
                };

                channel.BasicConsume(_options.GetPurchaseInboxQueueName(), autoAck: false, consumer);
                RaiseStatus($"Очередь подключена: {_options.GetPurchaseInboxQueueName()}", connected: true);

                await Task.Delay(Timeout.Infinite, token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                RaiseStatus($"Нет связи с RabbitMQ. Повтор подключения через 3 секунды. {ex.Message}", connected: false);
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
            finally
            {
                try { channel?.Close(); } catch { }
                channel?.Dispose();
                try { connection?.Close(); } catch { }
                connection?.Dispose();
            }
        }
    }

    private PendingPurchaseModel DeserializePurchase(byte[] payload)
    {
        var dto = JsonSerializer.Deserialize<IncomingPurchaseDto>(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidOperationException("Пустое сообщение о покупке.");

        var items = dto.Items?
            .Select(x => new PurchaseItemInput(x.ProductId, x.Quantity, x.Price, x.CategoryId))
            .ToList() ?? new List<PurchaseItemInput>();

        var initialAmount = dto.InitialAmount > 0 ? dto.InitialAmount : items.Sum(x => x.Total);

        return new PendingPurchaseModel(
            dto.ReceiptId,
            string.IsNullOrWhiteSpace(dto.DeviceCode) ? _options.MachineName : dto.DeviceCode,
            string.IsNullOrWhiteSpace(dto.WorkstationCode) ? _options.WorkstationCode : dto.WorkstationCode,
            initialAmount,
            items,
            DateTime.UtcNow);
    }

    private void RaiseStatus(string status, bool connected)
        => StatusChanged?.Invoke(this, new InboxStatusChangedEventArgs(status, connected));

    public async ValueTask DisposeAsync() => await StopAsync(CancellationToken.None);
    public void Dispose()
    {
        try
        {
            _cts?.Cancel();
        }
        catch { }
    }

    private sealed class IncomingPurchaseDto
    {
        public int ReceiptId { get; set; }
        public string? DeviceCode { get; set; }
        public string? WorkstationCode { get; set; }
        public decimal InitialAmount { get; set; }
        public List<IncomingPurchaseItemDto>? Items { get; set; }
    }

    private sealed class IncomingPurchaseItemDto
    {
        public int ProductId { get; set; }
        public decimal Quantity { get; set; }
        public decimal Price { get; set; }
        public int? CategoryId { get; set; }
    }
}
