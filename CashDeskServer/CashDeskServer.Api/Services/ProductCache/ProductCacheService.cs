using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Infrastructure.Persistence.Entities;
using CashDeskServer.Api.Models.Cash;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace CashDeskServer.Api.Services.ProductCache;

public sealed class ProductCacheService : IProductCacheService
{
    private readonly CashDeskLocalDbContext _db;
    private readonly ErpClient _erpClient;
    private readonly IConfiguration _configuration;
    private readonly IOptionsMonitor<ProductCacheOptions> _options;

    public ProductCacheService(
        CashDeskLocalDbContext db,
        ErpClient erpClient,
        IConfiguration configuration,
        IOptionsMonitor<ProductCacheOptions> options)
    {
        _db = db;
        _erpClient = erpClient;
        _configuration = configuration;
        _options = options;
    }

    public async Task<ProductCacheRefreshResult> RefreshProductsFromErpAsync(CancellationToken cancellationToken)
    {
        if (!_options.CurrentValue.Enabled)
        {
            return new ProductCacheRefreshResult(0, 0, DateTime.UtcNow);
        }

        var sharedKey = GetInternalSharedKey();
        var products = await _erpClient.GetProductsForSyncAsync(sharedKey, cancellationToken);
        var now = DateTime.UtcNow;
        var productMap = products
            .Where(x => !string.IsNullOrWhiteSpace(x.Barcode))
            .GroupBy(x => x.Id)
            .Select(x => x.Last())
            .ToDictionary(x => x.Id);

        var existing = await _db.CachedProducts.ToListAsync(cancellationToken);
        var existingByErpProductId = existing.ToDictionary(x => x.ErpProductId);

        foreach (var product in productMap.Values)
        {
            if (existingByErpProductId.TryGetValue(product.Id, out var cached))
            {
                ApplyProductSnapshot(cached, product, now);
                continue;
            }

            _db.CachedProducts.Add(new CachedProductEntity
            {
                ErpProductId = product.Id,
                Name = product.Name,
                Barcode = product.Barcode!.Trim(),
                Price = product.Price,
                Unit = string.IsNullOrWhiteSpace(product.Unit) ? "pcs" : product.Unit.Trim(),
                IsWeighted = product.IsWeighted,
                IsActive = product.IsActive,
                UpdatedAt = product.UpdatedAt ?? now,
                CachedAt = now
            });
        }

        foreach (var cached in existing.Where(x => !productMap.ContainsKey(x.ErpProductId)))
        {
            cached.IsActive = false;
            cached.CachedAt = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new ProductCacheRefreshResult(productMap.Count, productMap.Values.Count(x => x.IsActive), now);
    }

    public async Task<ErpProductDto?> GetByBarcodeAsync(string barcode, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            return null;
        }

        var normalizedBarcode = barcode.Trim();
        var entity = await _db.CachedProducts
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Barcode == normalizedBarcode && x.IsActive, cancellationToken);

        return entity is null ? null : ToDto(entity);
    }

    public async Task<ErpProductDto?> GetByErpProductIdAsync(int productId, CancellationToken cancellationToken)
    {
        var entity = await _db.CachedProducts
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.ErpProductId == productId && x.IsActive, cancellationToken);

        return entity is null ? null : ToDto(entity);
    }

    public async Task<IReadOnlyCollection<ErpProductDto>> SearchLocalAsync(string? query, CancellationToken cancellationToken)
    {
        var normalized = query?.Trim();
        var items = _db.CachedProducts
            .AsNoTracking()
            .Where(x => x.IsActive);

        if (!string.IsNullOrWhiteSpace(normalized))
        {
            items = items.Where(x => x.Name.Contains(normalized) || x.Barcode.Contains(normalized));
        }

        var entities = await items
            .OrderBy(x => x.Name)
            .Take(50)
            .ToListAsync(cancellationToken);

        return entities.Select(ToDto).ToList();
    }

    public async Task UpsertProductAsync(ErpProductDto product, CancellationToken cancellationToken)
    {
        if (!_options.CurrentValue.Enabled || string.IsNullOrWhiteSpace(product.Barcode))
        {
            return;
        }

        var now = DateTime.UtcNow;
        var entity = await _db.CachedProducts
            .FirstOrDefaultAsync(x => x.ErpProductId == product.Id, cancellationToken);

        if (entity is null)
        {
            entity = await _db.CachedProducts
                .FirstOrDefaultAsync(x => x.Barcode == product.Barcode.Trim(), cancellationToken);
        }

        if (entity is null)
        {
            entity = new CachedProductEntity();
            _db.CachedProducts.Add(entity);
        }

        ApplyProductSnapshot(entity, product, now);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ProductCacheStatusSnapshot> GetStatusAsync(CancellationToken cancellationToken)
    {
        var count = await _db.CachedProducts.CountAsync(x => x.IsActive, cancellationToken);
        var lastUpdate = await _db.CachedProducts
            .AsNoTracking()
            .OrderByDescending(x => x.CachedAt)
            .Select(x => (DateTime?)x.CachedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return new ProductCacheStatusSnapshot(count, lastUpdate);
    }

    private string GetInternalSharedKey()
    {
        return _configuration["InternalApi:SharedKey"]
            ?? _configuration["Erp:InternalSharedKey"]
            ?? "internal-shared-key";
    }

    private static void ApplyProductSnapshot(CachedProductEntity entity, ErpProductDto product, DateTime cachedAtUtc)
    {
        entity.ErpProductId = product.Id;
        entity.Name = product.Name;
        entity.Barcode = product.Barcode?.Trim() ?? entity.Barcode;
        entity.Price = product.Price;
        entity.Unit = string.IsNullOrWhiteSpace(product.Unit) ? "pcs" : product.Unit.Trim();
        entity.IsWeighted = product.IsWeighted;
        entity.IsActive = product.IsActive;
        entity.UpdatedAt = product.UpdatedAt
            ?? (entity.UpdatedAt == default ? cachedAtUtc : entity.UpdatedAt);
        entity.CachedAt = cachedAtUtc;
    }

    private static ErpProductDto ToDto(CachedProductEntity entity)
    {
        return new ErpProductDto(
            entity.ErpProductId,
            entity.Name,
            entity.Price,
            entity.Barcode,
            entity.Unit,
            entity.IsWeighted,
            entity.IsActive,
            entity.UpdatedAt);
    }
}
