using CashDeskServer.Api.Models.Sync;
using Microsoft.Extensions.Options;

namespace CashDeskServer.Api.Services.Sync;

public sealed class SyncQueueBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SyncQueueBackgroundService> _logger;
    private readonly SyncOptions _options;

    public SyncQueueBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<SyncQueueBackgroundService> logger,
        IOptions<SyncOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(5, _options.IntervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<ISyncQueueProcessor>();
                var result = await processor.ProcessPendingAsync(stoppingToken);

                if (result.ProcessedCount > 0)
                {
                    _logger.LogInformation(
                        "Синхронизация чеков: обработано {Processed}, успешно {Completed}, с ошибкой {Failed}",
                        result.ProcessedCount,
                        result.CompletedCount,
                        result.FailedCount);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не получилось выполнить фоновую синхронизацию");
            }

            await Task.Delay(interval, stoppingToken);
        }
    }
}
