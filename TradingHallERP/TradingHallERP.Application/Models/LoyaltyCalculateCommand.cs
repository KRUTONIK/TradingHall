namespace TradingHallERP.Application.Models;

public sealed record LoyaltyCalculateCommand(
    int ReceiptId,
    int CashierId,
    string DeviceCode,
    string? CustomerPhone,
    decimal InitialAmount,
    string? CouponCode,
    decimal RequestedBonuses,
    string WorkstationCode,
    IReadOnlyCollection<SaleItemDto> Items);
