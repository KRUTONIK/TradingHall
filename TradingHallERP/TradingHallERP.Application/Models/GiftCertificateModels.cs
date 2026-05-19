namespace TradingHallERP.Application.Models;

public sealed record GiftCertificateDto(
    int Id,
    string Code,
    decimal InitialAmount,
    decimal Balance,
    string Status,
    DateTime CreatedAt,
    DateTime? UsedAt,
    string? LastReceiptId);

public sealed record ValidateGiftCertificateRequest(string Code, decimal Amount);

public sealed record ValidateGiftCertificateResponse(
    string Code,
    decimal InitialAmount,
    decimal Balance,
    string Status,
    decimal Amount,
    decimal CreditedAmount,
    decimal WillBurnAmount,
    bool IsValid,
    string Message);

public sealed record RedeemGiftCertificateRequest(
    string Code,
    decimal Amount,
    string? ReceiptId = null);
