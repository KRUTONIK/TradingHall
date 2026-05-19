using CashDeskEmailService.Api.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CashDeskEmailService.Api.Services;

public sealed class ReceiptPdfBuilder : IReceiptPdfBuilder
{
    static ReceiptPdfBuilder()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public Task<byte[]> BuildReceiptPdfAsync(ReceiptEmailModel receipt, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var bytes = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Margin(24);
                    page.DefaultTextStyle(x => x.FontSize(10));
                    page.Header().Column(column =>
                    {
                        column.Item().Text("Кассовый чек").FontSize(18).Bold();
                        column.Item().Text($"Локальный чек: {receipt.LocalReceiptId}");
                        column.Item().Text($"Чек ERP: {(receipt.ErpReceiptId?.ToString() ?? "-")}");
                        column.Item().Text($"Дата и время: {receipt.CreatedAt:dd.MM.yyyy HH:mm:ss}");
                        column.Item().Text($"Кассир: {receipt.CashierName ?? "-"}");
                        column.Item().Text($"Рабочее место: {receipt.WorkstationCode ?? "-"}");
                    });

                    page.Content().PaddingVertical(12).Column(column =>
                    {
                        column.Spacing(8);
                        column.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn(3);
                                columns.RelativeColumn(2);
                                columns.RelativeColumn();
                                columns.RelativeColumn();
                                columns.RelativeColumn();
                            });

                            AddHeaderCell(table, "Товар");
                            AddHeaderCell(table, "Штрихкод");
                            AddHeaderCell(table, "Кол-во");
                            AddHeaderCell(table, "Цена");
                            AddHeaderCell(table, "Сумма");

                            foreach (var item in receipt.Items)
                            {
                                AddBodyCell(table, item.ProductName ?? $"Товар {item.ProductId}");
                                AddBodyCell(table, item.Barcode ?? "-");
                                AddBodyCell(table, item.Quantity.ToString("0.###"));
                                AddBodyCell(table, item.Price.ToString("0.00"));
                                AddBodyCell(table, item.LineTotal.ToString("0.00"));
                            }
                        });

                        column.Item().Text($"Сумма до скидки: {receipt.InitialAmount:0.00}");
                        column.Item().Text($"Скидка: {receipt.DiscountAmount:0.00}");
                        column.Item().Text($"Итог к оплате: {receipt.TotalAmount:0.00}").Bold();
                        column.Item().Text($"Оплачено: {receipt.PaidAmount:0.00}");

                        if (receipt.Payments.Count > 0)
                        {
                            column.Item().Text("Оплаты").Bold();
                            foreach (var payment in receipt.Payments)
                            {
                                column.Item().Text(BuildPaymentLine(payment));

                                if (string.Equals(payment.PaymentType, "Cash", StringComparison.OrdinalIgnoreCase))
                                {
                                    if (payment.ReceivedAmount is not null)
                                    {
                                        column.Item().Text($"Получено: {payment.ReceivedAmount:0.00}");
                                    }

                                    if (payment.ChangeAmount is not null)
                                    {
                                        column.Item().Text($"Сдача: {payment.ChangeAmount:0.00}");
                                    }
                                }

                                if (!string.IsNullOrWhiteSpace(payment.CertificateCode))
                                {
                                    column.Item().Text($"Сертификат: {payment.CertificateCode}");
                                }
                            }
                        }

                        if (!string.IsNullOrWhiteSpace(receipt.LoyaltyCustomerName)
                            || receipt.SpentBonuses > 0
                            || receipt.EarnedBonuses > 0
                            || !string.IsNullOrWhiteSpace(receipt.TerminalMessage))
                        {
                            column.Item().Text("Лояльность").Bold();
                            if (!string.IsNullOrWhiteSpace(receipt.LoyaltyCustomerName))
                            {
                                column.Item().Text($"Клиент: {receipt.LoyaltyCustomerName}");
                            }

                            column.Item().Text($"Бонусы списаны: {receipt.SpentBonuses:0.##}");
                            column.Item().Text($"Бонусы начислены: {receipt.EarnedBonuses:0.##}");
                            if (!string.IsNullOrWhiteSpace(receipt.TerminalMessage))
                            {
                                column.Item().Text(receipt.TerminalMessage);
                            }
                        }
                    });

                    page.Footer().AlignCenter().Text("Спасибо за покупку");
                });
            })
            .GeneratePdf();

        return Task.FromResult(bytes);
    }

    private static string BuildPaymentLine(ReceiptEmailPayment payment)
    {
        var paymentName = payment.PaymentType switch
        {
            "Cash" => "Наличные",
            "Card" => string.IsNullOrWhiteSpace(payment.ExternalProvider)
                ? "Карта"
                : $"Карта ({payment.ExternalProvider})",
            "GiftCertificate" => "Сертификат",
            "Mixed" => "Смешанная оплата",
            _ => payment.PaymentType
        };

        return $"{paymentName}: {payment.Amount:0.00}";
    }

    private static void AddHeaderCell(TableDescriptor table, string text)
    {
        table.Cell().Element(CellStyle).Text(text).Bold();
    }

    private static void AddBodyCell(TableDescriptor table, string text)
    {
        table.Cell().Element(CellStyle).Text(text);
    }

    private static IContainer CellStyle(IContainer container)
    {
        return container.Border(1).BorderColor(Colors.Grey.Lighten2).Padding(4);
    }
}
