using Microsoft.Extensions.Options;

namespace CashDeskServer.Api.Services.ProductCache;

public sealed class ProductCacheRefreshBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<ProductCacheOptions> _options;
    private readonly ILogger<ProductCacheRefreshBackgroundService> _logger;

    public ProductCacheRefreshBackgroundService(
        IServiceScopeFactory scopeFactory,
        IOptionsMonitor<ProductCacheOptions> options,
        ILogger<ProductCacheRefreshBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.CurrentValue.Enabled)
        {
            _logger.LogInformation("Кеш товаров отключён настройками.");
            return;
        }

        await RefreshOnceAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(Math.Max(10, _options.CurrentValue.RefreshIntervalSeconds)),
                    stoppingToken);

                await RefreshOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private async Task RefreshOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var availability = scope.ServiceProvider.GetRequiredService<IErpAvailabilityService>();
        var cache = scope.ServiceProvider.GetRequiredService<IProductCacheService>();

        if (!await availability.IsErpAvailableAsync(cancellationToken))
        {
            _logger.LogWarning("ERP недоступна. Работаем по локальному кешу товаров.");
            return;
        }

        try
        {
            var result = await cache.RefreshProductsFromErpAsync(cancellationToken);
            _logger.LogInformation(
                "Кеш товаров обновлён. Total={Total}, Active={Active}, UpdatedAt={UpdatedAt}",
                result.TotalCount,
                result.ActiveCount,
                result.RefreshedAtUtc);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Не удалось обновить кеш товаров.");
        }
    }
}
