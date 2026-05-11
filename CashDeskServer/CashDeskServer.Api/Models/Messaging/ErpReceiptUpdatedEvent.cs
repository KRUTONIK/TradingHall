using CashDeskServer.Api.Models.Cash;

namespace CashDeskServer.Api.Models.Messaging;

public sealed record ErpReceiptUpdatedEvent(
    string MessageId,
    string CorrelationId,
    int ReceiptId,
    string WorkstationCode,
    string Status,
    DateTime UpdatedAt,
    decimal InitialAmount,
    decimal FinalAmount,
    decimal SpentBonuses,
    decimal EarnedBonuses,
    decimal DiscountAmount,
    TerminalInfoDto? TerminalInfo,
    CouponPrintDto? CouponPrint,
    IReadOnlyCollection<int>? AppliedOfferIds,
    string? ErrorMessage);

public sealed record ReceiptUpdateProcessingResult(
    bool IsProcessed,
    bool IsDuplicate,
    string? LocalReceiptId,
    string Message,
    bool ShouldRetry = false);

public sealed record LocalReceiptEventDiagnostic(
    string LocalReceiptId,
    int ErpReceiptId,
    string? CorrelationId,
    string Status);
