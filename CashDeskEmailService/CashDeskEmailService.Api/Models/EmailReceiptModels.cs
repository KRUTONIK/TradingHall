namespace CashDeskEmailService.Api.Models;

public sealed class SendReceiptEmailRequest
{
    public string LocalReceiptId { get; set; } = string.Empty;
    public int? ErpReceiptId { get; set; }
    public string CustomerEmail { get; set; } = string.Empty;
    public string? Subject { get; set; }
    public string ReceiptText { get; set; } = string.Empty;
    public string? InvoiceText { get; set; }
    public string? CashierName { get; set; }
    public string? WorkstationCode { get; set; }
    public decimal TotalAmount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed record SendReceiptEmailResponse(
    string MessageId,
    string Status,
    string CustomerEmail,
    DateTime CreatedAt,
    DateTime? SentAt,
    string? ErrorMessage);

public sealed class EmailReceiptMessage
{
    public string MessageId { get; set; } = string.Empty;
    public string LocalReceiptId { get; set; } = string.Empty;
    public int? ErpReceiptId { get; set; }
    public string CustomerEmail { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string ReceiptText { get; set; } = string.Empty;
    public string? InvoiceText { get; set; }
    public string? CashierName { get; set; }
    public string? WorkstationCode { get; set; }
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = "Created";
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
    public string? ErrorMessage { get; set; }
}

public sealed record EmailMessage(
    string To,
    string Subject,
    string Body);
