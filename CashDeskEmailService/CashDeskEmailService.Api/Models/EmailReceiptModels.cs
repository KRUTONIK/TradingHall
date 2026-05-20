namespace CashDeskEmailService.Api.Models;

public static class EmailDocumentTypes
{
    public const string Receipt = "Receipt";
    public const string Invoice = "Invoice";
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

public sealed record SendReceiptEmailResponse(
    string MessageId,
    string Status,
    string CustomerEmail,
    DateTime CreatedAt,
    DateTime? SentAt,
    string? ErrorMessage,
    string AttachmentName,
    string DocumentType);

public sealed class EmailReceiptMessage
{
    public string MessageId { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string DocumentType { get; set; } = EmailDocumentTypes.Receipt;
    public string Subject { get; set; } = string.Empty;
    public string TextBody { get; set; } = string.Empty;
    public string HtmlBody { get; set; } = string.Empty;
    public string AttachmentName { get; set; } = string.Empty;
    public ReceiptEmailModel? Receipt { get; set; }
    public InvoiceEmailModel? Invoice { get; set; }
    public string Status { get; set; } = "Created";
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
    public string? ErrorMessage { get; set; }
}

public sealed record EmailMessage(
    string To,
    string Subject,
    string TextBody,
    string HtmlBody,
    IReadOnlyCollection<EmailAttachment> Attachments);

public sealed record EmailAttachment(
    string FileName,
    string ContentType,
    byte[] ContentBytes);

public sealed record EmailSendResult(
    bool Success,
    string? ErrorMessage = null);
