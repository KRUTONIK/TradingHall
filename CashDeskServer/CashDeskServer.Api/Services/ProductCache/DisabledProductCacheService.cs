using CashDeskServer.Api.Models.Cash;

namespace CashDeskServer.Api.Services.ProductCache;

public sealed class DisabledProductCacheService : IProductCacheService
{
    public Task<ProductCacheRefreshResult> RefreshProductsFromErpAsync(CancellationToken cancellationToken)
        => Task.FromResult(new ProductCacheRefreshResult(0, 0, DateTime.UtcNow));

    public Task<ErpProductDto?> GetByBarcodeAsync(string barcode, CancellationToken cancellationToken)
        => Task.FromResult<ErpProductDto?>(null);

    public Task<ErpProductDto?> GetByErpProductIdAsync(int productId, CancellationToken cancellationToken)
        => Task.FromResult<ErpProductDto?>(null);

    public Task<IReadOnlyCollection<ErpProductDto>> SearchLocalAsync(string? query, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<ErpProductDto>>(Array.Empty<ErpProductDto>());

    public Task UpsertProductAsync(ErpProductDto product, CancellationToken cancellationToken)
        => Task.CompletedTask;

    public Task<ProductCacheStatusSnapshot> GetStatusAsync(CancellationToken cancellationToken)
        => Task.FromResult(new ProductCacheStatusSnapshot(0, null));
}
