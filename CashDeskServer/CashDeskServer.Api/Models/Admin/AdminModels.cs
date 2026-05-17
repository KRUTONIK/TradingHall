using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Invoices;

namespace CashDeskServer.Api.Models.Admin;

public sealed class AdminShiftFilter
{
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public string? CashierLogin { get; set; }
    public string? Status { get; set; }
}

public sealed class AdminOperationFilter
{
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public string? OperationType { get; set; }
    public string? CashierLogin { get; set; }
    public string? LocalReceiptId { get; set; }
    public string? ShiftId { get; set; }
}

public sealed class AdminReceiptFilter
{
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public string? CashierLogin { get; set; }
    public string? Status { get; set; }
}

public sealed record AdminShiftDto(
    string ShiftId,
    string? CashierLogin,
    string? CashierName,
    string WorkstationCode,
    DateTime OpenedAt,
    DateTime? ClosedAt,
    string Status,
    int TotalReceipts,
    decimal TotalAmount);

public sealed record AdminReceiptDto(
    string LocalReceiptId,
    int ErpReceiptId,
    string Status,
    string SyncStatus,
    decimal InitialAmount,
    decimal FinalAmount,
    decimal PaidAmount,
    string? PaymentType,
    string FiscalStatus,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record AdminPaymentDto(
    string LocalReceiptId,
    string? PaymentType,
    decimal PaidAmount,
    DateTime PaidAt);

public sealed record AdminOperationLogDto(
    int Id,
    string OperationId,
    string? ShiftId,
    string? LocalReceiptId,
    string OperationType,
    string? ActorLogin,
    string? ActorName,
    string? ActorRole,
    string? WorkstationCode,
    string Description,
    string? DetailsJson,
    DateTime CreatedAt);

public sealed record AdminShiftDetailsDto(
    AdminShiftDto Shift,
    IReadOnlyCollection<AdminReceiptDto> Receipts,
    IReadOnlyCollection<AdminPaymentDto> Payments,
    IReadOnlyCollection<InvoiceDto> Invoices,
    int SyncFailedCount,
    IReadOnlyCollection<AdminOperationLogDto> LastOperations);

public sealed record AdminReceiptDetailsDto(
    LocalReceipt Receipt,
    InvoiceDto? Invoice,
    IReadOnlyCollection<SyncQueueItemDto> SyncQueue,
    IReadOnlyCollection<AdminOperationLogDto> Operations);

public sealed record AdminSummaryDto(
    int TotalShifts,
    int OpenedShifts,
    int ClosedShifts,
    int TotalReceipts,
    decimal TotalAmount,
    int FiscalizedReceipts,
    int InvoicesCreated,
    int SyncPendingCount,
    int SyncFailedCount,
    int OperationsCount);
