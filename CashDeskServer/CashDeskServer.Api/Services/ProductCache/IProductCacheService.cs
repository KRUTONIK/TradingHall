using CashDeskServer.Api.Models.Cash;

namespace CashDeskServer.Api.Services.ProductCache;

public interface IProductCacheService
{
    Task<ProductCacheRefreshResult> RefreshProductsFromErpAsync(CancellationToken cancellationToken);
    Task<ErpProductDto?> GetByBarcodeAsync(string barcode, CancellationToken cancellationToken);
    Task<ErpProductDto?> GetByErpProductIdAsync(int productId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<ErpProductDto>> SearchLocalAsync(string? query, CancellationToken cancellationToken);
    Task UpsertProductAsync(ErpProductDto product, CancellationToken cancellationToken);
    Task<ProductCacheStatusSnapshot> GetStatusAsync(CancellationToken cancellationToken);
}

public sealed record ProductCacheRefreshResult(int TotalCount, int ActiveCount, DateTime RefreshedAtUtc);

public sealed record ProductCacheStatusSnapshot(int CachedProductsCount, DateTime? LastProductCacheUpdateAt);
