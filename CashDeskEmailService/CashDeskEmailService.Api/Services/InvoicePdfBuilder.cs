using CashDeskEmailService.Api.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CashDeskEmailService.Api.Services;

public sealed class InvoicePdfBuilder : IInvoicePdfBuilder
{
    static InvoicePdfBuilder()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public Task<byte[]> BuildInvoicePdfAsync(InvoiceEmailModel invoice, CancellationToken cancellationToken)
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
                        column.Item().Text("Товарная накладная").FontSize(18).Bold();
                        column.Item().Text($"Номер документа: {invoice.InvoiceNumber}");
                        column.Item().Text($"Локальный чек: {invoice.LocalReceiptId}");
                        column.Item().Text($"Чек ERP: {(invoice.ErpReceiptId?.ToString() ?? "-")}");
                        column.Item().Text($"Дата: {invoice.CreatedAt:dd.MM.yyyy HH:mm:ss}");
                        column.Item().Text($"Ответственный: {invoice.CashierName ?? "-"}");
                        column.Item().Text($"Рабочее место: {invoice.WorkstationCode ?? "-"}");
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

                            foreach (var item in invoice.Items)
                            {
                                AddBodyCell(table, item.ProductName ?? $"Товар {item.ProductId}");
                                AddBodyCell(table, item.Barcode ?? "-");
                                AddBodyCell(table, item.Quantity.ToString("0.###"));
                                AddBodyCell(table, item.Price.ToString("0.00"));
                                AddBodyCell(table, item.LineTotal.ToString("0.00"));
                            }
                        });

                        column.Item().Text($"Итоговая сумма: {invoice.TotalAmount:0.00}").Bold();
                        column.Item().PaddingTop(20).Text("Подпись покупателя: ____________________");
                        column.Item().Text("Подпись кассира: ____________________");
                    });
                });
            })
            .GeneratePdf();

        return Task.FromResult(bytes);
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
