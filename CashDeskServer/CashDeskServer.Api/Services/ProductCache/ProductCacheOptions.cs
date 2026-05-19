namespace CashDeskServer.Api.Services.ProductCache;

public sealed class ProductCacheOptions
{
    public bool Enabled { get; set; } = true;
    public int RefreshIntervalSeconds { get; set; } = 300;
    public int ErpTimeoutSeconds { get; set; } = 5;
    public bool AllowOfflineMode { get; set; } = true;
}
