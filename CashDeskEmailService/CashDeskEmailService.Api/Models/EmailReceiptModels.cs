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
    public decimal InitialAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public DateTime CreatedAt { get; set; }
    public IReadOnlyCollection<ReceiptEmailItem> Items { get; set; } = Array.Empty<ReceiptEmailItem>();
    public IReadOnlyCollection<ReceiptEmailPayment> Payments { get; set; } = Array.Empty<ReceiptEmailPayment>();
    public string? LoyaltyCustomerName { get; set; }
    public decimal SpentBonuses { get; set; }
    public decimal EarnedBonuses { get; set; }
    public string? TerminalMessage { get; set; }
}

public sealed record ReceiptEmailItem(
    string? ProductName,
    int ProductId,
    decimal Quantity,
    decimal Price,
    decimal LineTotal);

public sealed record ReceiptEmailPayment(
    string PaymentType,
    decimal Amount,
    decimal? ReceivedAmount,
    decimal? ChangeAmount,
    string? CertificateCode);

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
    public decimal InitialAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public IReadOnlyCollection<ReceiptEmailItem> Items { get; set; } = Array.Empty<ReceiptEmailItem>();
    public IReadOnlyCollection<ReceiptEmailPayment> Payments { get; set; } = Array.Empty<ReceiptEmailPayment>();
    public string? LoyaltyCustomerName { get; set; }
    public decimal SpentBonuses { get; set; }
    public decimal EarnedBonuses { get; set; }
    public string? TerminalMessage { get; set; }
    public string Status { get; set; } = "Created";
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
    public string? ErrorMessage { get; set; }
}

public sealed record EmailMessage(
    string To,
    string Subject,
    string TextBody,
    string HtmlBody);

public sealed record EmailSendResult(
    bool Success,
    string? ErrorMessage = null);
