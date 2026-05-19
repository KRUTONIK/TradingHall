using CashDeskServer.Api.Models.Admin;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Fiscal;
using CashDeskServer.Api.Models.Invoices;
using CashDeskServer.Api.Models.EmailReceipts;
using CashDeskServer.Api.Models.Messaging;
using CashDeskServer.Api.Models.Shifts;

namespace CashDeskServer.Api.Infrastructure.Persistence;

public interface ILocalCashDeskStorage
{
    Task<CashShift?> GetCurrentShiftAsync(string workstationCode, CancellationToken cancellationToken);
    Task<CashShift?> GetLastShiftAsync(string workstationCode, CancellationToken cancellationToken);
    Task<CashShift> OpenShiftAsync(string? cashierLogin, string? cashierName, string workstationCode, CancellationToken cancellationToken);
    Task<CloseShiftResult> CloseShiftAsync(string workstationCode, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<LocalReceiptHistoryItem>> GetShiftReceiptsAsync(string workstationCode, CancellationToken cancellationToken);
    Task<LocalReceipt> CreateDraftReceiptAsync(
        CreateDraftReceiptRequest request,
        string shiftId,
        string? cashierLogin,
        string? cashierName,
        string workstationCode,
        CancellationToken cancellationToken);
    Task<LocalReceipt> AddDraftItemAsync(
        string localReceiptId,
        ErpProductDto product,
        decimal quantity,
        CancellationToken cancellationToken);
    Task<LocalReceipt> UpdateDraftItemQuantityAsync(
        string localReceiptId,
        int productId,
        decimal quantity,
        CancellationToken cancellationToken);
    Task<LocalReceipt> DeleteDraftItemAsync(
        string localReceiptId,
        int productId,
        CancellationToken cancellationToken);
    Task<LocalReceipt> MarkDraftCalculatedAsync(
        string localReceiptId,
        CalculateReceiptResult erpResult,
        CancellationToken cancellationToken,
        string? customerPhone = null,
        decimal requestedBonuses = 0m);
    Task<LocalReceipt> MarkReceiptWaitingForLoyaltyAsync(
        string localReceiptId,
        string correlationId,
        CancellationToken cancellationToken,
        int? erpReceiptId = null);
    Task<LocalReceipt> MarkReceiptReadyForOfflinePaymentAsync(
        string localReceiptId,
        string message,
        CancellationToken cancellationToken);
    Task<LocalReceipt> MarkReceiptReadyWithoutLoyaltyAsync(
        string localReceiptId,
        CancellationToken cancellationToken);
    Task<LocalReceipt> MarkReceiptFailedAsync(
        string localReceiptId,
        string errorMessage,
        CancellationToken cancellationToken);
    Task<bool> IsReceiptEventProcessedAsync(
        string messageId,
        CancellationToken cancellationToken);
    Task<bool> RegisterReceiptEventAsync(
        string messageId,
        string? correlationId,
        string localReceiptId,
        CancellationToken cancellationToken);
    Task<LocalReceipt?> FindReceiptForEventAsync(
        string? correlationId,
        int erpReceiptId,
        CancellationToken cancellationToken);
    Task<IReadOnlyCollection<LocalReceiptEventDiagnostic>> GetActiveReceiptDiagnosticsAsync(
        CancellationToken cancellationToken);
    Task<LocalReceipt?> ApplyReceiptUpdatedEventAsync(
        ErpReceiptUpdatedEvent receiptEvent,
        CancellationToken cancellationToken);
    Task<LocalReceipt> SaveCalculatedReceiptAsync(
        CashCalculateRequest request,
        CalculateReceiptResult erpResult,
        string shiftId,
        string? cashierLogin,
        string? cashierName,
        string workstationCode,
        CancellationToken cancellationToken);
    Task<LocalReceipt?> GetReceiptAsync(string? localReceiptId, int? erpReceiptId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<LocalReceiptPaymentDto>> GetReceiptPaymentsAsync(string localReceiptId, CancellationToken cancellationToken);
    Task<LocalReceipt> UpdateReceiptPaymentAsync(string localReceiptId, string paymentType, decimal amount, CancellationToken cancellationToken);
    Task<LocalReceipt> UpdateReceiptPaymentAsync(
        string localReceiptId,
        string paymentType,
        decimal amount,
        string? certificateCode,
        decimal? receivedAmount,
        decimal? changeAmount,
        decimal? burnedAmount,
        CancellationToken cancellationToken);
    Task<LocalReceipt> UpdateReceiptPaymentAsync(
        string localReceiptId,
        string paymentType,
        decimal amount,
        string? certificateCode,
        decimal? receivedAmount,
        decimal? changeAmount,
        decimal? burnedAmount,
        string? externalProvider,
        string? externalPaymentId,
        CancellationToken cancellationToken);
    Task<ExternalPaymentDto> AddExternalPaymentAsync(
        string localReceiptId,
        string provider,
        string providerPaymentId,
        string? providerPaymentIntentId,
        string status,
        decimal amount,
        string currency,
        string? confirmationUrl,
        string? lastError,
        CancellationToken cancellationToken);
    Task<ExternalPaymentDto?> GetExternalPaymentAsync(string paymentId, CancellationToken cancellationToken);
    Task<ExternalPaymentDto> UpdateExternalPaymentStatusAsync(
        string providerPaymentId,
        string? providerPaymentIntentId,
        string status,
        DateTime? paidAt,
        string? lastError,
        CancellationToken cancellationToken);
    Task<LocalReceipt> CancelReceiptAsync(string localReceiptId, CancellationToken cancellationToken);
    Task<LocalReceipt> MarkReceiptConfirmedAsync(string localReceiptId, CancellationToken cancellationToken);
    Task<LocalReceipt> MarkReceiptCompletedOfflineAsync(
        string localReceiptId,
        string message,
        CancellationToken cancellationToken);
    Task<LocalReceipt> MarkOfflineReceiptImportedAsync(
        string localReceiptId,
        int erpReceiptId,
        CancellationToken cancellationToken);
    Task<LocalReceipt> MarkReceiptRolledBackAsync(string localReceiptId, CancellationToken cancellationToken);
    Task<LocalReceipt> MarkReceiptSyncPendingAsync(string localReceiptId, CancellationToken cancellationToken);
    Task<LocalReceipt> UpdateFiscalInfoAsync(string localReceiptId, FiscalizationResult result, CancellationToken cancellationToken);
    Task AddSyncQueueItemAsync(
        string localReceiptId,
        string operationType,
        string payloadJson,
        string? lastError,
        CancellationToken cancellationToken);
    Task<IReadOnlyCollection<SyncQueueItemDto>> GetPendingSyncItemsAsync(CancellationToken cancellationToken);
    Task MarkSyncQueueItemFailedAsync(int id, string errorMessage, CancellationToken cancellationToken);
    Task MarkSyncQueueItemCompletedAsync(int id, CancellationToken cancellationToken);
    Task<int> CountInvoicesForDateAsync(DateTime date, CancellationToken cancellationToken);
    Task<InvoiceDto> AddInvoiceAsync(InvoiceDto invoice, CancellationToken cancellationToken);
    Task<InvoiceDto?> GetInvoiceByNumberAsync(string invoiceNumber, CancellationToken cancellationToken);
    Task<InvoiceDto?> GetInvoiceByReceiptIdAsync(string localReceiptId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<InvoiceDto>> GetInvoicesByShiftIdAsync(string shiftId, CancellationToken cancellationToken);
    Task<InvoiceDto> MarkInvoicePrintedAsync(string invoiceNumber, CancellationToken cancellationToken);
    Task<LocalEmailReceiptLogDto> AddEmailReceiptLogAsync(LocalEmailReceiptLogDto log, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<LocalEmailReceiptLogDto>> GetEmailReceiptLogsByReceiptAsync(string localReceiptId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<LocalEmailReceiptLogDto>> GetEmailReceiptLogsByShiftAsync(string shiftId, CancellationToken cancellationToken);
    Task AddOperationLogAsync(AdminOperationLogDto operationLog, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<AdminShiftDto>> GetShiftsAsync(AdminShiftFilter filter, CancellationToken cancellationToken);
    Task<AdminShiftDetailsDto?> GetShiftDetailsAsync(string shiftId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<AdminReceiptDto>> GetAdminReceiptsAsync(AdminReceiptFilter filter, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<AdminReceiptDto>> GetReceiptsByShiftAsync(string shiftId, CancellationToken cancellationToken);
    Task<AdminReceiptDetailsDto?> GetReceiptDetailsAsync(string localReceiptId, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<AdminOperationLogDto>> GetOperationLogsAsync(AdminOperationFilter filter, CancellationToken cancellationToken);
    Task<AdminSummaryDto> GetAdminSummaryAsync(DateTime? dateFrom, DateTime? dateTo, CancellationToken cancellationToken);
}

public sealed record SyncQueueItemDto(
    int Id,
    string LocalReceiptId,
    string OperationType,
    string PayloadJson,
    string Status,
    int TryCount,
    string? LastError,
    DateTime CreatedAt,
    DateTime? LastTryAt,
    DateTime? CompletedAt);
