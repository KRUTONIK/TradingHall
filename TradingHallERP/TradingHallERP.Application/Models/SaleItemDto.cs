namespace TradingHallERP.Application.Models;

public sealed record SaleItemDto(int ProductId, decimal Quantity, decimal Price, int? CategoryId = null);
