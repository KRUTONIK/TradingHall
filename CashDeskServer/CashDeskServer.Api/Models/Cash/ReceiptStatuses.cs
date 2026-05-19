namespace CashDeskServer.Api.Models.Cash;

public static class ReceiptStatuses
{
    public const string Draft = "Draft";
    public const string Created = "Created";
    public const string SentToErp = "SentToErp";
    public const string WaitingForLoyalty = "WaitingForLoyalty";
    public const string ReadyForPayment = "ReadyForPayment";
    public const string PaymentInProgress = "PaymentInProgress";
    public const string PartiallyPaid = "PartiallyPaid";
    public const string Paid = "Paid";
    public const string CompletedOffline = "CompletedOffline";
    public const string PaymentCancelled = "PaymentCancelled";
    public const string Confirmed = "Confirmed";
    public const string Fiscalized = "Fiscalized";
    public const string RolledBack = "RolledBack";
    public const string Cancelled = "Cancelled";
    public const string SyncPending = "SyncPending";
    public const string Synced = "Synced";
    public const string SyncFailed = "SyncFailed";
    public const string Failed = "Failed";
}
