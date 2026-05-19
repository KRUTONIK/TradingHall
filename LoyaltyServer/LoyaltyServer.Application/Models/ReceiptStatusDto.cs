namespace LoyaltyServer.Application.Models;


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
    string? LastError = null,
    IReadOnlyCollection<ReceiptItemStatusDto>? Items = null);
