namespace CashDeskServer.Api.Infrastructure.Persistence.Entities;

public sealed class LocalReceiptEntity
{
    public int Id { get; set; }
    public string LocalReceiptId { get; set; } = string.Empty;
    public int ErpReceiptId { get; set; }
    public string ShiftId { get; set; } = string.Empty;
    public string? CashierLogin { get; set; }
    public string? CashierName { get; set; }
    public string WorkstationCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? CustomerPhone { get; set; }
    public decimal InitialAmount { get; set; }
    public decimal FinalAmount { get; set; }
    public decimal RequestedBonuses { get; set; }
    public decimal PaidAmount { get; set; }
    public string? PaymentType { get; set; }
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
    public List<LocalReceiptItemEntity> Items { get; set; } = new();
    public List<LocalReceiptPaymentEntity> Payments { get; set; } = new();
    public List<ExternalPaymentEntity> ExternalPayments { get; set; } = new();
}
