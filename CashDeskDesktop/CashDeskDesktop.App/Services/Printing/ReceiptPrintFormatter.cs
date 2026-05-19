using System.Globalization;
using System.Text;

namespace CashDeskDesktop.App.Services.Printing;

public static class ReceiptPrintFormatter
{
    public static string FormatReceipt(ReceiptPrintModel receipt)
    {
        if (receipt.Items.Count == 0)
        {
            throw new InvalidOperationException("В чеке нет товаров для печати");
        }

        var builder = new StringBuilder();
        builder.AppendLine("Магазин / Торговый зал");
        builder.AppendLine($"Чек № {receipt.LocalReceiptId}");
        builder.AppendLine($"ERP чек: {receipt.ErpReceiptId}");
        builder.AppendLine($"Дата: {receipt.CreatedAt.ToLocalTime():dd.MM.yyyy HH:mm:ss}");
        builder.AppendLine($"Кассир: {receipt.CashierName ?? "-"}");
        builder.AppendLine($"Рабочее место: {receipt.WorkstationCode}");
        builder.AppendLine();
        builder.AppendLine("Товары:");

        for (var index = 0; index < receipt.Items.Count; index++)
        {
            var item = receipt.Items[index];
            builder.AppendLine($"{index + 1}. {item.ProductName}");
            builder.AppendLine($"   {FormatNumber(item.Quantity)} x {FormatMoney(item.Price)} = {FormatMoney(item.LineTotal)}");
        }

        builder.AppendLine();
        builder.AppendLine($"Сумма до скидки: {FormatMoney(receipt.InitialAmount)}");
        builder.AppendLine($"Скидка: {FormatMoney(receipt.DiscountAmount)}");
        builder.AppendLine($"Итого: {FormatMoney(receipt.FinalAmount)}");
        builder.AppendLine();
        builder.AppendLine("Оплата:");

        if (receipt.Payments.Count == 0)
        {
            builder.AppendLine("Оплата не указана");
        }
        else
        {
            foreach (var payment in receipt.Payments)
            {
                builder.AppendLine($"{TranslatePaymentType(payment.PaymentType)}: {FormatMoney(payment.Amount)}");

                if (payment.ReceivedAmount is > 0)
                {
                    builder.AppendLine($"Получено: {FormatMoney(payment.ReceivedAmount.Value)}");
                }

                if (payment.ChangeAmount is > 0)
                {
                    builder.AppendLine($"Сдача: {FormatMoney(payment.ChangeAmount.Value)}");
                }

                if (!string.IsNullOrWhiteSpace(payment.CertificateCode))
                {
                    builder.AppendLine($"Сертификат: {payment.CertificateCode}");
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(receipt.FiscalNumber)
            || !string.IsNullOrWhiteSpace(receipt.FiscalDocumentNumber)
            || !string.IsNullOrWhiteSpace(receipt.FiscalSign))
        {
            builder.AppendLine();
            builder.AppendLine($"ФН: {receipt.FiscalNumber ?? "-"}");
            builder.AppendLine($"ФД: {receipt.FiscalDocumentNumber ?? "-"}");
            builder.AppendLine($"ФП: {receipt.FiscalSign ?? "-"}");
        }

        builder.AppendLine();
        builder.AppendLine(receipt.FooterMessage);

        return builder.ToString();
    }

    public static string FormatInvoice(InvoicePrintModel invoice)
    {
        if (string.IsNullOrWhiteSpace(invoice.InvoiceText))
        {
            throw new InvalidOperationException("Текст накладной не указан");
        }

        return invoice.InvoiceText;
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

    private static string FormatMoney(decimal value)
    {
        return $"{value.ToString("N2", CultureInfo.CurrentCulture)} ₽";
    }

    private static string FormatNumber(decimal value)
    {
        return value.ToString("0.###", CultureInfo.CurrentCulture);
    }
}
