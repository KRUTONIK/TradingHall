using System.Net;
using System.Text;
using CashDeskEmailService.Api.Models;

namespace CashDeskEmailService.Api.Services;

public static class ReceiptEmailBuilder
{
    public static EmailMessage Build(EmailReceiptMessage receipt)
    {
        var subject = string.IsNullOrWhiteSpace(receipt.Subject)
            ? $"Ваш чек №{receipt.LocalReceiptId}"
            : receipt.Subject;

        return new EmailMessage(
            receipt.CustomerEmail,
            subject,
            BuildTextBody(receipt),
            BuildHtmlBody(receipt));
    }

    public static string BuildTextBody(EmailReceiptMessage receipt)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"Ваш чек №{receipt.LocalReceiptId}");
        builder.AppendLine($"Дата: {receipt.CreatedAt:yyyy-MM-dd HH:mm:ss} UTC");
        builder.AppendLine($"Кассир: {receipt.CashierName ?? "-"}");
        builder.AppendLine($"Рабочее место: {receipt.WorkstationCode ?? "-"}");
        builder.AppendLine();

        if (receipt.Items.Count > 0)
        {
            builder.AppendLine("Товары:");
            var index = 1;
            foreach (var item in receipt.Items)
            {
                builder.AppendLine(
                    $"{index++}. {item.ProductName ?? $"Товар {item.ProductId}"}: {item.Quantity:0.###} x {item.Price:0.00} = {item.LineTotal:0.00}");
            }

            builder.AppendLine();
        }
        else
        {
            builder.AppendLine(receipt.ReceiptText);
            builder.AppendLine();
        }

        builder.AppendLine($"Сумма до скидки: {receipt.InitialAmount:0.00}");
        builder.AppendLine($"Скидка: {receipt.DiscountAmount:0.00}");
        builder.AppendLine($"Итого: {receipt.TotalAmount:0.00}");

        if (receipt.Payments.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("Оплата:");
            foreach (var payment in receipt.Payments)
            {
                builder.AppendLine($"{TranslatePaymentType(payment.PaymentType)}: {payment.Amount:0.00}");
                if (payment.ReceivedAmount is > 0)
                {
                    builder.AppendLine($"Получено: {payment.ReceivedAmount:0.00}");
                }

                if (payment.ChangeAmount is > 0)
                {
                    builder.AppendLine($"Сдача: {payment.ChangeAmount:0.00}");
                }

                if (!string.IsNullOrWhiteSpace(payment.CertificateCode))
                {
                    builder.AppendLine($"Сертификат: {payment.CertificateCode}");
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(receipt.TerminalMessage)
            || receipt.SpentBonuses > 0
            || receipt.EarnedBonuses > 0)
        {
            builder.AppendLine();
            builder.AppendLine("Лояльность:");
            if (!string.IsNullOrWhiteSpace(receipt.LoyaltyCustomerName))
            {
                builder.AppendLine($"Клиент: {receipt.LoyaltyCustomerName}");
            }

            builder.AppendLine($"Бонусы списаны: {receipt.SpentBonuses:0.##}");
            builder.AppendLine($"Бонусы начислены: {receipt.EarnedBonuses:0.##}");
            if (!string.IsNullOrWhiteSpace(receipt.TerminalMessage))
            {
                builder.AppendLine(receipt.TerminalMessage);
            }
        }

        if (!string.IsNullOrWhiteSpace(receipt.InvoiceText))
        {
            builder.AppendLine();
            builder.AppendLine("Товарная накладная:");
            builder.AppendLine(receipt.InvoiceText);
        }

        builder.AppendLine();
        builder.AppendLine("Спасибо за покупку!");
        return builder.ToString();
    }

    public static string BuildHtmlBody(EmailReceiptMessage receipt)
    {
        var builder = new StringBuilder();
        builder.AppendLine("<!doctype html><html><body style=\"font-family:Arial,sans-serif;color:#1f2937;\">");
        builder.AppendLine("<h2>Магазин / Торговый зал</h2>");
        builder.AppendLine($"<h3>Ваш чек №{Html(receipt.LocalReceiptId)}</h3>");
        builder.AppendLine("<p>");
        builder.AppendLine($"Дата: {receipt.CreatedAt:yyyy-MM-dd HH:mm:ss} UTC<br>");
        builder.AppendLine($"Кассир: {Html(receipt.CashierName ?? "-")}<br>");
        builder.AppendLine($"Рабочее место: {Html(receipt.WorkstationCode ?? "-")}");
        builder.AppendLine("</p>");

        if (receipt.Items.Count > 0)
        {
            builder.AppendLine("<table border=\"1\" cellpadding=\"6\" cellspacing=\"0\" style=\"border-collapse:collapse;\">");
            builder.AppendLine("<thead><tr><th>Товар</th><th>Количество</th><th>Цена</th><th>Сумма</th></tr></thead><tbody>");
            foreach (var item in receipt.Items)
            {
                builder.AppendLine("<tr>");
                builder.AppendLine($"<td>{Html(item.ProductName ?? $"Товар {item.ProductId}")}</td>");
                builder.AppendLine($"<td>{item.Quantity:0.###}</td>");
                builder.AppendLine($"<td>{item.Price:0.00}</td>");
                builder.AppendLine($"<td>{item.LineTotal:0.00}</td>");
                builder.AppendLine("</tr>");
            }

            builder.AppendLine("</tbody></table>");
        }
        else
        {
            builder.AppendLine($"<pre>{Html(receipt.ReceiptText)}</pre>");
        }

        builder.AppendLine("<h3>Итоги</h3>");
        builder.AppendLine("<ul>");
        builder.AppendLine($"<li>Сумма до скидки: {receipt.InitialAmount:0.00}</li>");
        builder.AppendLine($"<li>Скидка: {receipt.DiscountAmount:0.00}</li>");
        builder.AppendLine($"<li><strong>Итого: {receipt.TotalAmount:0.00}</strong></li>");
        builder.AppendLine("</ul>");

        if (receipt.Payments.Count > 0)
        {
            builder.AppendLine("<h3>Оплата</h3><ul>");
            foreach (var payment in receipt.Payments)
            {
                builder.Append("<li>");
                builder.Append($"{Html(TranslatePaymentType(payment.PaymentType))}: {payment.Amount:0.00}");
                if (payment.ReceivedAmount is > 0)
                {
                    builder.Append($", получено: {payment.ReceivedAmount:0.00}");
                }

                if (payment.ChangeAmount is > 0)
                {
                    builder.Append($", сдача: {payment.ChangeAmount:0.00}");
                }

                if (!string.IsNullOrWhiteSpace(payment.CertificateCode))
                {
                    builder.Append($", сертификат: {Html(payment.CertificateCode)}");
                }

                builder.AppendLine("</li>");
            }

            builder.AppendLine("</ul>");
        }

        if (!string.IsNullOrWhiteSpace(receipt.TerminalMessage)
            || receipt.SpentBonuses > 0
            || receipt.EarnedBonuses > 0)
        {
            builder.AppendLine("<h3>Лояльность</h3><ul>");
            if (!string.IsNullOrWhiteSpace(receipt.LoyaltyCustomerName))
            {
                builder.AppendLine($"<li>Клиент: {Html(receipt.LoyaltyCustomerName)}</li>");
            }

            builder.AppendLine($"<li>Бонусы списаны: {receipt.SpentBonuses:0.##}</li>");
            builder.AppendLine($"<li>Бонусы начислены: {receipt.EarnedBonuses:0.##}</li>");
            if (!string.IsNullOrWhiteSpace(receipt.TerminalMessage))
            {
                builder.AppendLine($"<li>{Html(receipt.TerminalMessage)}</li>");
            }

            builder.AppendLine("</ul>");
        }

        if (!string.IsNullOrWhiteSpace(receipt.InvoiceText))
        {
            builder.AppendLine("<h3>Товарная накладная</h3>");
            builder.AppendLine($"<pre>{Html(receipt.InvoiceText)}</pre>");
        }

        builder.AppendLine("<p><strong>Спасибо за покупку!</strong></p>");
        builder.AppendLine("</body></html>");
        return builder.ToString();
    }

    private static string TranslatePaymentType(string paymentType)
    {
        return paymentType switch
        {
            "Cash" => "Наличные",
            "Card" => "Карта",
            "GiftCertificate" => "Сертификат",
            "Mixed" => "Смешанная оплата",
            _ => paymentType
        };
    }

    private static string Html(string value)
    {
        return WebUtility.HtmlEncode(value);
    }
}
