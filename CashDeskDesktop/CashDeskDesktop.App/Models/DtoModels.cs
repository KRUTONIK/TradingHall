namespace CashDeskDesktop.App.Models;

public sealed class LoginRequest
{
    public string Login { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public sealed class LoginResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public string Role { get; set; } = string.Empty;
    public string? ActorId { get; set; }
    public string? DisplayName { get; set; }

    public bool IsAdmin =>
        string.Equals(Role, "Manager", StringComparison.OrdinalIgnoreCase)
        || string.Equals(Role, "Admin", StringComparison.OrdinalIgnoreCase);
}

public sealed class EnsureWorkstationRequest
{
    public string WorkstationCode { get; set; } = string.Empty;
    public string MachineName { get; set; } = Environment.MachineName;
}

public sealed class EnsureWorkstationResponse
{
    public string WorkstationCode { get; set; } = string.Empty;
    public string QueueName { get; set; } = string.Empty;
    public bool IsReady { get; set; }
}

public class ShiftDto
{
    public string ShiftId { get; set; } = string.Empty;
    public string? CashierLogin { get; set; }
    public string? CashierName { get; set; }
    public string WorkstationCode { get; set; } = string.Empty;
    public DateTime OpenedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public string Status { get; set; } = string.Empty;
    public int TotalReceipts { get; set; }
    public decimal TotalAmount { get; set; }
}

public sealed class CloseShiftResponse
{
    public string ShiftId { get; set; } = string.Empty;
    public DateTime OpenedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public int TotalReceipts { get; set; }
    public decimal TotalAmount { get; set; }
}

public sealed class CreateDraftReceiptResponse
{
    public string LocalReceiptId { get; set; } = string.Empty;
    public LocalReceiptDto Receipt { get; set; } = new();
}

public sealed class LocalReceiptDto
{
    public string LocalReceiptId { get; set; } = string.Empty;
    public string ShiftId { get; set; } = string.Empty;
    public string? CashierLogin { get; set; }
    public string? CashierName { get; set; }
    public string WorkstationCode { get; set; } = string.Empty;
    public int ErpReceiptId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? CustomerPhone { get; set; }
    public decimal InitialAmount { get; set; }
    public decimal FinalAmount { get; set; }
    public decimal RequestedBonuses { get; set; }
    public decimal PaidAmount { get; set; }
    public string? PaymentType { get; set; }
    public List<LocalReceiptPaymentDto> Payments { get; set; } = new();
    public List<ReceiptItemDto> Items { get; set; } = new();
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string FiscalStatus { get; set; } = "NotFiscalized";
    public string? FiscalNumber { get; set; }
    public string? FiscalDocumentNumber { get; set; }
    public string? FiscalSign { get; set; }
    public DateTime? FiscalizedAt { get; set; }
    public string? FiscalErrorMessage { get; set; }
    public string? CorrelationId { get; set; }
    public string? LastReceiptEventMessageId { get; set; }
    public string SyncStatus { get; set; } = "NotRequired";
    public string? LastSyncError { get; set; }
    public DateTime? SyncedAt { get; set; }
    public int SyncTryCount { get; set; }
    public bool IsOfflineCreated { get; set; }
}

public sealed class LocalReceiptPaymentDto
{
    public int Id { get; set; }
    public string LocalReceiptId { get; set; } = string.Empty;
    public string PaymentType { get; set; } = string.Empty;
    public string? CertificateCode { get; set; }
    public decimal Amount { get; set; }
    public decimal? ReceivedAmount { get; set; }
    public decimal? ChangeAmount { get; set; }
    public decimal? BurnedAmount { get; set; }
    public string? ExternalProvider { get; set; }
    public string? ExternalPaymentId { get; set; }
    public DateTime PaidAt { get; set; }
}

public sealed class ReceiptItemDto
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal Price { get; set; }
    public string? ProductName { get; set; }
    public string? Barcode { get; set; }
    public decimal LineTotal => Quantity * Price;
}

public sealed class ReceiptHistoryItemDto
{
    public string LocalReceiptId { get; set; } = string.Empty;
    public int ErpReceiptId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? CustomerPhone { get; set; }
    public decimal InitialAmount { get; set; }
    public decimal FinalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public string? PaymentType { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<ReceiptItemDto> Items { get; set; } = new();
}

public sealed class AddReceiptItemRequest
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
}

public sealed class AddItemByBarcodeRequest
{
    public string? Barcode { get; set; }
    public decimal Quantity { get; set; }
}

public sealed class ErpProductDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string? Barcode { get; set; }
    public string Unit { get; set; } = "pcs";
    public bool IsWeighted { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? UpdatedAt { get; set; }
}

public sealed class CashDeskStatusDto
{
    public string Mode { get; set; } = "Online";
    public bool ErpAvailable { get; set; }
    public DateTime? LastErpCheckAt { get; set; }
    public DateTime? LastProductCacheUpdateAt { get; set; }
    public int CachedProductsCount { get; set; }
}

public sealed class CalculateReceiptResponse
{
    public LocalReceiptDto Receipt { get; set; } = new();
    public CalculateReceiptResult ErpResult { get; set; } = new();
}

public sealed class SendReceiptToErpResponse
{
    public string LocalReceiptId { get; set; } = string.Empty;
    public int ErpReceiptId { get; set; }
    public string? CorrelationId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public LocalReceiptDto Receipt { get; set; } = new();
}

public sealed class CalculateReceiptResult
{
    public int ReceiptId { get; set; }
    public string Status { get; set; } = string.Empty;
    public decimal FinalAmount { get; set; }
    public decimal SpentBonuses { get; set; }
    public decimal EarnedBonuses { get; set; }
    public decimal DiscountAmount { get; set; }
    public TerminalInfoDto? TerminalInfo { get; set; }
    public CouponPrintDto? CouponPrint { get; set; }
    public List<int> AppliedOfferIds { get; set; } = new();
}

public sealed class TerminalInfoDto
{
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public decimal BonusBalance { get; set; }
    public string Message { get; set; } = string.Empty;
}

public sealed class CouponPrintDto
{
    public string CouponCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
}

public sealed class PayReceiptRequest
{
    public string LocalReceiptId { get; set; } = string.Empty;
    public string PaymentType { get; set; } = "Cash";
    public decimal Amount { get; set; }
    public string? CertificateCode { get; set; }
}

public sealed class PayReceiptResponse
{
    public LocalReceiptDto Receipt { get; set; } = new();
    public string Message { get; set; } = string.Empty;
    public decimal CreditedAmount { get; set; }
    public decimal ReceivedAmount { get; set; }
    public decimal ChangeAmount { get; set; }
    public decimal RemainingAmountAfterPayment { get; set; }
    public decimal BurnedAmount { get; set; }
}

public sealed class CreateCardPaymentRequest
{
    public decimal Amount { get; set; }
}

public sealed class CreateCardPaymentResponse
{
    public string PaymentId { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string ProviderSessionId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "rub";
    public string CheckoutUrl { get; set; } = string.Empty;
    public string ConfirmationUrl { get; set; } = string.Empty;
}

public sealed class CardPaymentStatusResponse
{
    public string PaymentId { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public bool Paid { get; set; }
    public string Message { get; set; } = string.Empty;
    public LocalReceiptDto? Receipt { get; set; }
}

public sealed class CancelReceiptResponse
{
    public LocalReceiptDto Receipt { get; set; } = new();
    public string Message { get; set; } = string.Empty;
}

public sealed class ConfirmPaidRequest
{
    public string LocalReceiptId { get; set; } = string.Empty;
}

public sealed class ConfirmReceiptResponse
{
    public LocalReceiptDto Receipt { get; set; } = new();
    public WorkflowResult? ErpResult { get; set; }
    public string? Message { get; set; }
}

public sealed class WorkflowResult
{
    public int ReceiptId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public CouponPrintDto? CouponPrint { get; set; }
    public List<CouponPrintDto>? CouponPrints { get; set; }
}

public sealed class RollbackWorkflowRequest
{
    public string? LocalReceiptId { get; set; }
    public int? ReceiptId { get; set; }
    public string Reason { get; set; } = "Откат со стороны кассы";
}

public sealed class FiscalizeResponse
{
    public LocalReceiptDto Receipt { get; set; } = new();
    public string Message { get; set; } = string.Empty;
    public string? FiscalNumber { get; set; }
    public string? FiscalDocumentNumber { get; set; }
    public string? FiscalSign { get; set; }
    public DateTime? FiscalizedAt { get; set; }
}

public sealed class PrintReceiptResponse
{
    public string ReceiptText { get; set; } = string.Empty;
}

public sealed class InvoiceDto
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string LocalReceiptId { get; set; } = string.Empty;
    public int ErpReceiptId { get; set; }
    public string ShiftId { get; set; } = string.Empty;
    public string? CustomerPhone { get; set; }
    public string? CashierName { get; set; }
    public string WorkstationCode { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? PrintedAt { get; set; }
    public string Status { get; set; } = string.Empty;
    public string InvoiceText { get; set; } = string.Empty;
}

public sealed class CreateInvoiceResponse
{
    public InvoiceDto Invoice { get; set; } = new();
    public string Message { get; set; } = string.Empty;
}

public sealed class InvoicePrintResponse
{
    public string InvoiceNumber { get; set; } = string.Empty;
    public string InvoiceText { get; set; } = string.Empty;
}

public sealed class SendEmailReceiptRequest
{
    public string CustomerEmail { get; set; } = string.Empty;
}

public sealed class SendEmailReceiptResponse
{
    public string Status { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string AttachmentName { get; set; } = string.Empty;
    public SendReceiptEmailResponse EmailResult { get; set; } = new();
}

public sealed class SendReceiptEmailResponse
{
    public string MessageId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
    public string? ErrorMessage { get; set; }
    public string AttachmentName { get; set; } = string.Empty;
    public string DocumentType { get; set; } = string.Empty;
}

public sealed class SyncStatusDto
{
    public int PendingCount { get; set; }
    public int FailedCount { get; set; }
    public int CompletedCount { get; set; }
    public DateTime? LastSyncAt { get; set; }
    public bool HasProblems { get; set; }
}

public sealed class SyncQueueItemDto
{
    public int Id { get; set; }
    public string LocalReceiptId { get; set; } = string.Empty;
    public string OperationType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int TryCount { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastTryAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public sealed class SyncProcessResponse
{
    public int ProcessedCount { get; set; }
    public int CompletedCount { get; set; }
    public int FailedCount { get; set; }
    public int StillPendingCount { get; set; }
}

public sealed class AdminShiftDto : ShiftDto
{
}

public sealed class AdminReceiptDto
{
    public string LocalReceiptId { get; set; } = string.Empty;
    public int ErpReceiptId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string SyncStatus { get; set; } = string.Empty;
    public decimal InitialAmount { get; set; }
    public decimal FinalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public string? PaymentType { get; set; }
    public string FiscalStatus { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class AdminShiftDetailsDto
{
    public AdminShiftDto Shift { get; set; } = new();
    public List<AdminReceiptDto> Receipts { get; set; } = new();
    public List<InvoiceDto> Invoices { get; set; } = new();
    public int SyncFailedCount { get; set; }
    public List<AdminOperationLogDto> LastOperations { get; set; } = new();
}

public sealed class AdminReceiptDetailsDto
{
    public LocalReceiptDto Receipt { get; set; } = new();
    public InvoiceDto? Invoice { get; set; }
    public List<SyncQueueItemDto> SyncQueue { get; set; } = new();
    public List<AdminOperationLogDto> Operations { get; set; } = new();
}

public sealed class AdminOperationLogDto
{
    public int Id { get; set; }
    public string OperationId { get; set; } = string.Empty;
    public string? ShiftId { get; set; }
    public string? LocalReceiptId { get; set; }
    public string OperationType { get; set; } = string.Empty;
    public string? ActorLogin { get; set; }
    public string? ActorName { get; set; }
    public string? ActorRole { get; set; }
    public string? WorkstationCode { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? DetailsJson { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class AdminSummaryDto
{
    public int TotalShifts { get; set; }
    public int OpenedShifts { get; set; }
    public int ClosedShifts { get; set; }
    public int TotalReceipts { get; set; }
    public decimal TotalAmount { get; set; }
    public int FiscalizedReceipts { get; set; }
    public int InvoicesCreated { get; set; }
    public int SyncPendingCount { get; set; }
    public int SyncFailedCount { get; set; }
    public int OperationsCount { get; set; }
}
