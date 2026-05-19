using System.Net;
using System.Text;
using CashDeskEmailService.Api.Models;

namespace CashDeskEmailService.Api.Services;

public static class DocumentEmailBuilder
{
    public static EmailReceiptMessage CreateMessage(SendReceiptEmailRequest request, DateTime createdAt)
    {
        var documentType = NormalizeDocumentType(request.DocumentType);
        var message = new EmailReceiptMessage
        {
            MessageId = Guid.NewGuid().ToString("N"),
            CustomerEmail = request.CustomerEmail.Trim(),
            DocumentType = documentType,
            CreatedAt = createdAt,
            Receipt = request.Receipt,
            Invoice = request.Invoice
        };

        if (documentType == EmailDocumentTypes.Invoice)
        {
            var invoice = request.Invoice ?? throw new InvalidOperationException("PDF-документ не сформирован");
            message.Subject = $"Товарная накладная №{invoice.LocalReceiptId}";
            message.TextBody = "Здравствуйте! Во вложении находится товарная накладная в формате PDF.";
            message.HtmlBody = "<p>Здравствуйте! Во вложении находится товарная накладная в формате PDF.</p>";
            message.AttachmentName = $"invoice_{invoice.LocalReceiptId}.pdf";
        }
        else
        {
            var receipt = request.Receipt ?? throw new InvalidOperationException("PDF-документ не сформирован");
            message.Subject = $"Ваш чек №{receipt.LocalReceiptId}";
            message.TextBody = "Здравствуйте! Во вложении находится PDF-чек по вашей покупке.";
            message.HtmlBody = "<p>Здравствуйте! Во вложении находится PDF-чек по вашей покупке.</p>";
            message.AttachmentName = $"receipt_{receipt.LocalReceiptId}.pdf";
        }

        return message;
    }

    public static EmailMessage BuildEmailMessage(EmailReceiptMessage message, EmailAttachment attachment)
    {
        return new EmailMessage(
            message.CustomerEmail,
            message.Subject,
            message.TextBody,
            message.HtmlBody,
            [attachment]);
    }

    public static string BuildReceiptTextSummary(ReceiptEmailModel receipt)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Чек №{receipt.LocalReceiptId}");
        builder.AppendLine($"Дата: {receipt.CreatedAt:dd.MM.yyyy HH:mm:ss}");
        builder.AppendLine($"Итого: {receipt.TotalAmount:0.00}");
        builder.AppendLine("Спасибо за покупку.");
        return builder.ToString();
    }

    public static string BuildInvoiceTextSummary(InvoiceEmailModel invoice)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Товарная накладная №{invoice.InvoiceNumber}");
        builder.AppendLine($"Дата: {invoice.CreatedAt:dd.MM.yyyy HH:mm:ss}");
        builder.AppendLine($"Итого: {invoice.TotalAmount:0.00}");
        return builder.ToString();
    }

    public static string BuildReceiptHtmlSummary(ReceiptEmailModel receipt)
    {
        return $"<p>Чек №{Html(receipt.LocalReceiptId)}</p><p>Итого: {receipt.TotalAmount:0.00}</p><p>Спасибо за покупку.</p>";
    }

    public static string BuildInvoiceHtmlSummary(InvoiceEmailModel invoice)
    {
        return $"<p>Товарная накладная №{Html(invoice.InvoiceNumber)}</p><p>Итого: {invoice.TotalAmount:0.00}</p>";
    }

    private static string NormalizeDocumentType(string? documentType)
    {
        return string.Equals(documentType, EmailDocumentTypes.Invoice, StringComparison.OrdinalIgnoreCase)
            ? EmailDocumentTypes.Invoice
            : EmailDocumentTypes.Receipt;
    }

    private static string Html(string value)
    {
        return WebUtility.HtmlEncode(value);
    }
}
