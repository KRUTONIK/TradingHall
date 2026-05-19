namespace TradingHallERP.Application.Models;

public sealed record SaleItemDto(
    int ProductId,
    decimal Quantity,
    decimal Price,
    int? CategoryId = null,
    string? ProductName = null,
    string? Barcode = null)
{
    public decimal LineTotal => Quantity * Price;
}
