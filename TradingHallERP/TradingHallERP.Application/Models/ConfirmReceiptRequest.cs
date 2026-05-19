namespace TradingHallERP.Application.Models;

public sealed record ConfirmReceiptRequest(
    int ReceiptId,
    string WorkstationCode,
    string? CorrelationId = null,
    string? LocalReceiptId = null,
    string? PaymentType = null,
    decimal? PaidAmount = null,
    decimal? FinalAmount = null,
    DateTime? PaidAt = null,
    string? CashierLogin = null,
    string? CashierName = null,
    IReadOnlyCollection<ConfirmReceiptPaymentDto>? Payments = null);

public sealed record ConfirmReceiptPaymentDto(
    string PaymentType,
    decimal Amount,
    DateTime PaidAt,
    string? CertificateCode = null,
    string? ExternalProvider = null,
    string? ExternalPaymentId = null);
