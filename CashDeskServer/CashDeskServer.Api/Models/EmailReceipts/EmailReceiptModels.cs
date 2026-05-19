namespace CashDeskServer.Api.Models.EmailReceipts;

public static class EmailDocumentTypes
{
    public const string Receipt = "Receipt";
    public const string Invoice = "Invoice";
}

public sealed class SendEmailReceiptRequest
{
    public string CustomerEmail { get; set; } = string.Empty;
}

public sealed class SendReceiptEmailRequest
{
    public string CustomerEmail { get; set; } = string.Empty;
    public string DocumentType { get; set; } = EmailDocumentTypes.Receipt;
    public ReceiptEmailModel? Receipt { get; set; }
    public InvoiceEmailModel? Invoice { get; set; }
}

public sealed class ReceiptEmailModel
{
    public string LocalReceiptId { get; set; } = string.Empty;
    public int? ErpReceiptId { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CashierName { get; set; }
    public string? WorkstationCode { get; set; }
    public decimal InitialAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public string? LoyaltyCustomerName { get; set; }
    public decimal SpentBonuses { get; set; }
    public decimal EarnedBonuses { get; set; }
    public string? TerminalMessage { get; set; }
    public IReadOnlyCollection<ReceiptEmailItem> Items { get; set; } = Array.Empty<ReceiptEmailItem>();
    public IReadOnlyCollection<ReceiptEmailPayment> Payments { get; set; } = Array.Empty<ReceiptEmailPayment>();
}

public sealed class InvoiceEmailModel
{
    public string LocalReceiptId { get; set; } = string.Empty;
    public string InvoiceNumber { get; set; } = string.Empty;
    public int? ErpReceiptId { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CashierName { get; set; }
    public string? WorkstationCode { get; set; }
    public decimal TotalAmount { get; set; }
    public IReadOnlyCollection<InvoiceEmailItem> Items { get; set; } = Array.Empty<InvoiceEmailItem>();
}

public sealed record ReceiptEmailItem(
    string? ProductName,
    string? Barcode,
    int ProductId,
    decimal Quantity,
    decimal Price,
    decimal LineTotal);

public sealed record InvoiceEmailItem(
    string? ProductName,
    string? Barcode,
    int ProductId,
    decimal Quantity,
    decimal Price,
    decimal LineTotal);

public sealed record ReceiptEmailPayment(
    string PaymentType,
    decimal Amount,
    decimal? ReceivedAmount,
    decimal? ChangeAmount,
    string? CertificateCode,
    string? ExternalProvider,
    string? ExternalPaymentId);

public sealed class SendReceiptEmailResponse
{
    public string MessageId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
    public string? ErrorMessage { get; set; }
    public string AttachmentName { get; set; } = string.Empty;
    public string DocumentType { get; set; } = EmailDocumentTypes.Receipt;
}

public sealed class SendEmailReceiptResponse
{
    public string Status { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string AttachmentName { get; set; } = string.Empty;
    public SendReceiptEmailResponse EmailResult { get; set; } = new();
}

public sealed record LocalEmailReceiptLogDto(
    int Id,
    string LocalReceiptId,
    string CustomerEmail,
    string DocumentType,
    string? AttachmentFileName,
    string? MessageId,
    string Status,
    string? ErrorMessage,
    DateTime CreatedAt,
    DateTime? SentAt);
