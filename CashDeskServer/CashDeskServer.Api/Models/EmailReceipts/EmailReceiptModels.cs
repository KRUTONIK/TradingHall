namespace CashDeskServer.Api.Models.EmailReceipts;

public sealed class SendEmailReceiptRequest
{
    public string CustomerEmail { get; set; } = string.Empty;
    public bool IncludeInvoice { get; set; }
}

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

public sealed class SendReceiptEmailResponse
{
    public string MessageId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
    public string? ErrorMessage { get; set; }
}

public sealed record SendEmailReceiptResponse(
    string Message,
    SendReceiptEmailResponse EmailResult);

public sealed record LocalEmailReceiptLogDto(
    int Id,
    string LocalReceiptId,
    string CustomerEmail,
    string? MessageId,
    string Status,
    string? ErrorMessage,
    DateTime CreatedAt,
    DateTime? SentAt);
