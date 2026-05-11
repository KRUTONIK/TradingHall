namespace LoyaltyServer.Application.Models;

public sealed record ReceiptItemStatusDto(int ProductId, decimal Quantity, decimal Price);

public sealed record ReceiptStatusDto(
    int Id,
    string Status,
    string DeviceCode,
    decimal InitialAmount,
    decimal FinalAmount,
    decimal RequestedBonuses,
    string? CustomerPhoneSnapshot,
    string? TerminalInfoJson,
    string? CouponPrintJson,
    IReadOnlyCollection<ReceiptItemStatusDto>? Items = null);
