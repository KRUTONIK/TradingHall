namespace CashDeskServer.Api.Infrastructure.Persistence.Entities;

public sealed class CachedProductEntity
{
    public int Id { get; set; }
    public int ErpProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string Unit { get; set; } = "pcs";
    public bool IsWeighted { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAt { get; set; }
    public DateTime CachedAt { get; set; }
}
