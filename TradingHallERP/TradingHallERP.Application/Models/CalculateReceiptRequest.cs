namespace TradingHallERP.Application.Models;

public sealed record CalculateReceiptRequest(
    string DeviceCode,
    string? CustomerPhone,
    decimal InitialAmount,
    string? CouponCode,
    decimal RequestedBonuses,
    string WorkstationCode,
    IReadOnlyCollection<SaleItemDto> Items,
    string? CorrelationId = null);
