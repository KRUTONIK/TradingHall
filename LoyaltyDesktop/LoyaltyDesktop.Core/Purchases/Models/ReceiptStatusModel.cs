namespace LoyaltyDesktop.Core.Purchases.Models;

public sealed record ReceiptStatusModel(
    int Id,
    string Status,
    string DeviceCode,
    decimal InitialAmount,
    decimal FinalAmount,
    decimal RequestedBonuses,
    string? CustomerPhoneSnapshot,
    string? TerminalInfoJson,
    string? CouponPrintJson,
    string? LastError = null);
