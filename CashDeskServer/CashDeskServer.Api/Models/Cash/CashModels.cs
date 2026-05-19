namespace CashDeskServer.Api.Models.Cash;

public sealed record CashCalculateRequest(
    string DeviceCode,
    string? CustomerPhone,
    decimal InitialAmount,
    string? CouponCode,
    decimal RequestedBonuses,
    IReadOnlyCollection<CashItemRequest>? Items);

public sealed record CreateDraftReceiptRequest(
    string? CustomerPhone,
    decimal RequestedBonuses);

public sealed record AddReceiptItemRequest(
    int ProductId,
    decimal Quantity);

public sealed record AddReceiptItemByBarcodeRequest(
    string? Barcode,
    decimal Quantity);

public sealed record UpdateReceiptItemQuantityRequest(decimal Quantity);

public sealed record CalculateDraftReceiptRequest(
    string? CustomerPhone,
    decimal RequestedBonuses);

public sealed record CashItemRequest(
    int ProductId,
    decimal Quantity,
    decimal Price,
    string? ProductName = null,
    string? Barcode = null)
{
    public decimal LineTotal => Quantity * Price;
}

public sealed record PayReceiptRequest(
    string LocalReceiptId,
    string PaymentType,
    decimal Amount,
    string? CertificateCode = null);

public sealed record CreateCardPaymentRequest(decimal Amount);

public sealed record ConfirmPaidRequest(string LocalReceiptId);

public sealed record ConfirmReceiptRequest(string? LocalReceiptId, int? ReceiptId);

public sealed record RollbackWorkflowRequest(string? LocalReceiptId, int? ReceiptId, string Reason);

public sealed record ErpCalculateReceiptRequest(
    string DeviceCode,
    string? CustomerPhone,
    decimal InitialAmount,
    string? CouponCode,
    decimal RequestedBonuses,
    string WorkstationCode,
    IReadOnlyCollection<CashItemRequest> Items,
    string? CorrelationId = null);

public sealed record ErpSubmitReceiptRequest(
    string DeviceCode,
    decimal InitialAmount,
    string WorkstationCode,
    string? CorrelationId,
    IReadOnlyCollection<CashItemRequest> Items,
    string? LocalReceiptId = null,
    string? CashierLogin = null,
    string? CashierName = null,
    string? ShiftId = null);

public sealed record ErpReceiptWorkflowRequest(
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
    IReadOnlyCollection<ErpReceiptPaymentRequest>? Payments = null);

public sealed record ErpReceiptPaymentRequest(
    string PaymentType,
    decimal Amount,
    DateTime PaidAt,
    string? CertificateCode = null,
    string? ExternalProvider = null,
    string? ExternalPaymentId = null);

public sealed record ErpRollbackReceiptRequest(int ReceiptId, string WorkstationCode, string Reason, string? CorrelationId = null);

public sealed record ErpImportOfflineReceiptRequest(
    string DeviceCode,
    decimal InitialAmount,
    decimal FinalAmount,
    string WorkstationCode,
    IReadOnlyCollection<CashItemRequest> Items,
    string? LocalReceiptId = null,
    string? CashierLogin = null,
    string? CashierName = null,
    string? ShiftId = null,
    string? CustomerPhone = null,
    string? PaymentType = null,
    decimal? PaidAmount = null,
    DateTime? PaidAt = null,
    IReadOnlyCollection<ErpReceiptPaymentRequest>? Payments = null,
    bool IsOfflineReceipt = true,
    bool LoyaltyApplied = false,
    DateTime? CreatedAt = null,
    string? CorrelationId = null);

public sealed record CalculateReceiptResponse(LocalReceipt Receipt, CalculateReceiptResult ErpResult);

public sealed record SendReceiptToErpResponse(
    string LocalReceiptId,
    int ErpReceiptId,
    string? CorrelationId,
    string Status,
    string Message,
    LocalReceipt Receipt);

public sealed record CreateDraftReceiptResponse(string LocalReceiptId, LocalReceipt Receipt);

public sealed record PayReceiptResponse(
    LocalReceipt Receipt,
    string Message,
    decimal CreditedAmount = 0m,
    decimal ReceivedAmount = 0m,
    decimal ChangeAmount = 0m,
    decimal RemainingAmountAfterPayment = 0m,
    decimal BurnedAmount = 0m);

public sealed record CreateCardPaymentResponse(
    string PaymentId,
    string Provider,
    string ProviderSessionId,
    string Status,
    decimal Amount,
    string Currency,
    string CheckoutUrl)
{
    public string ConfirmationUrl => CheckoutUrl;
}

public sealed record CardPaymentStatusResponse(
    string PaymentId,
    string Provider,
    string Status,
    bool Paid,
    string Message,
    LocalReceipt? Receipt = null);

public sealed record ConfirmReceiptResponse(LocalReceipt Receipt, WorkflowResult ErpResult);

public sealed record RollbackReceiptResponse(LocalReceipt Receipt, WorkflowResult ErpResult);

public sealed record CancelReceiptResponse(LocalReceipt Receipt, string Message);

public sealed record ErpProductDto(
    int Id,
    string Name,
    decimal Price,
    string? Barcode,
    string Unit = "pcs",
    bool IsWeighted = false,
    bool IsActive = true,
    DateTime? UpdatedAt = null);

public sealed class ErpReceiptStatusDto
{
    public int Id { get; set; }
    public string Status { get; set; } = string.Empty;
    public decimal InitialAmount { get; set; }
    public decimal FinalAmount { get; set; }
    public string? TerminalInfoJson { get; set; }
    public string? CouponPrintJson { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class LocalReceipt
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
    public IReadOnlyCollection<LocalReceiptPaymentDto> Payments { get; set; } = Array.Empty<LocalReceiptPaymentDto>();
    public IReadOnlyCollection<CashItemRequest> Items { get; set; } = Array.Empty<CashItemRequest>();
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

public sealed record CashDeskStatusResponse(
    string Mode,
    bool ErpAvailable,
    DateTime? LastErpCheckAt,
    DateTime? LastProductCacheUpdateAt,
    int CachedProductsCount);

public sealed record LocalReceiptPaymentDto(
    int Id,
    string LocalReceiptId,
    string PaymentType,
    string? CertificateCode,
    decimal Amount,
    decimal? ReceivedAmount,
    decimal? ChangeAmount,
    decimal? BurnedAmount,
    string? ExternalProvider,
    string? ExternalPaymentId,
    DateTime PaidAt);

public sealed record ExternalPaymentDto(
    int Id,
    string LocalReceiptId,
    string Provider,
    string ProviderPaymentId,
    string? ProviderPaymentIntentId,
    string Status,
    decimal Amount,
    string Currency,
    string? ConfirmationUrl,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? PaidAt,
    string? LastError);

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

public sealed record LocalReceiptHistoryItem(
    string LocalReceiptId,
    int ErpReceiptId,
    string Status,
    string? CustomerPhone,
    decimal InitialAmount,
    decimal FinalAmount,
    decimal PaidAmount,
    string? PaymentType,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyCollection<CashItemRequest> Items);

public sealed record CalculateReceiptResult(
    int ReceiptId,
    string Status,
    decimal FinalAmount,
    decimal SpentBonuses,
    decimal EarnedBonuses,
    decimal DiscountAmount,
    TerminalInfoDto? TerminalInfo,
    CouponPrintDto? CouponPrint,
    IReadOnlyCollection<int> AppliedOfferIds);

public sealed record TerminalInfoDto(
    string? CustomerName,
    string? CustomerPhone,
    decimal BonusBalance,
    string Message);

public sealed record CouponPrintDto(
    string CouponCode,
    string Description,
    DateTime ExpiresAt);

public sealed class WorkflowResult
{
    public bool Success { get; set; } = true;
    public int ErpReceiptId { get; set; }
    public int ReceiptId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public CouponPrintDto? CouponPrint { get; set; }
    public IReadOnlyCollection<CouponPrintDto>? CouponPrints { get; set; }
}
