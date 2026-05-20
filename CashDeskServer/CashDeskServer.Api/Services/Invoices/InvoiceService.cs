using System.Text;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Invoices;

namespace CashDeskServer.Api.Services.Invoices;

public sealed class InvoiceService : IInvoiceService
{
    private static readonly HashSet<string> CompletedReceiptStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Paid",
        "CompletedOffline",
        "Confirmed",
        "Fiscalized",
        "Synced"
    };

    private readonly ILocalCashDeskStorage _storage;

    public InvoiceService(ILocalCashDeskStorage storage)
    {
        _storage = storage;
    }

    public async Task<CreateInvoiceResponse> CreateInvoiceAsync(
        string localReceiptId,
        CancellationToken cancellationToken)
    {
        var receipt = await _storage.GetReceiptAsync(localReceiptId, null, cancellationToken);
        if (receipt is null)
        {
            throw new InvalidOperationException("Чек не найден");
        }

        var existingInvoice = await _storage.GetInvoiceByReceiptIdAsync(localReceiptId, cancellationToken);
        if (existingInvoice is not null)
        {
            return new CreateInvoiceResponse(existingInvoice, "Накладная по этому чеку уже создана");
        }

        if (!CompletedReceiptStatuses.Contains(receipt.Status))
        {
            throw new InvalidOperationException("Накладную можно создать только по завершённому чеку");
        }

        var now = DateTime.UtcNow;
        var invoiceNumber = await GenerateInvoiceNumberAsync(now, cancellationToken);
        var invoice = new InvoiceDto
        {
            InvoiceNumber = invoiceNumber,
            LocalReceiptId = receipt.LocalReceiptId,
            ErpReceiptId = receipt.ErpReceiptId,
            ShiftId = receipt.ShiftId,
            CustomerPhone = receipt.CustomerPhone,
            CashierName = receipt.CashierName ?? receipt.CashierLogin,
            WorkstationCode = receipt.WorkstationCode,
            TotalAmount = receipt.FinalAmount,
            CreatedAt = now,
            Status = "Created",
            InvoiceText = BuildInvoiceText(invoiceNumber, receipt, now)
        };

        var savedInvoice = await _storage.AddInvoiceAsync(invoice, cancellationToken);
        return new CreateInvoiceResponse(savedInvoice, "Накладная создана");
    }

    public async Task<InvoicePrintResponse> PrintInvoiceAsync(
        string invoiceNumber,
        CancellationToken cancellationToken)
    {
        var invoice = await _storage.GetInvoiceByNumberAsync(invoiceNumber, cancellationToken);
        if (invoice is null)
        {
            throw new InvalidOperationException("Накладная не найдена");
        }

        var printedInvoice = await _storage.MarkInvoicePrintedAsync(invoiceNumber, cancellationToken);
        return new InvoicePrintResponse(printedInvoice.InvoiceNumber, printedInvoice.InvoiceText);
    }

    public async Task<InvoiceDto> GetInvoiceAsync(
        string invoiceNumber,
        CancellationToken cancellationToken)
    {
        return await _storage.GetInvoiceByNumberAsync(invoiceNumber, cancellationToken)
            ?? throw new InvalidOperationException("Накладная не найдена");
    }

    public async Task<InvoiceDto> GetReceiptInvoiceAsync(
        string localReceiptId,
        CancellationToken cancellationToken)
    {
        return await _storage.GetInvoiceByReceiptIdAsync(localReceiptId, cancellationToken)
            ?? throw new InvalidOperationException("Накладная по этому чеку ещё не создана");
    }

    public Task<IReadOnlyCollection<InvoiceDto>> GetInvoicesByShiftAsync(
        string shiftId,
        CancellationToken cancellationToken)
    {
        return _storage.GetInvoicesByShiftIdAsync(shiftId, cancellationToken);
    }

    private async Task<string> GenerateInvoiceNumberAsync(DateTime now, CancellationToken cancellationToken)
    {
        var count = await _storage.CountInvoicesForDateAsync(now, cancellationToken);
        return $"INV-{now:yyyyMMdd}-{count + 1:000000}";
    }

    private static string BuildInvoiceText(string invoiceNumber, LocalReceipt receipt, DateTime createdAt)
    {
        var builder = new StringBuilder();

        builder.AppendLine("ТОВАРНАЯ НАКЛАДНАЯ");
        builder.AppendLine($"Номер накладной: {invoiceNumber}");
        builder.AppendLine($"Номер локального чека: {receipt.LocalReceiptId}");
        builder.AppendLine($"Номер чека ERP: {receipt.ErpReceiptId}");
        builder.AppendLine($"Дата: {createdAt:yyyy-MM-dd HH:mm:ss} UTC");
        builder.AppendLine($"Кассир: {receipt.CashierName ?? receipt.CashierLogin ?? "Не указан"}");
        builder.AppendLine($"Рабочее место: {receipt.WorkstationCode}");
        builder.AppendLine($"Телефон покупателя: {receipt.CustomerPhone ?? "Не указан"}");
        builder.AppendLine();
        builder.AppendLine("Товары:");

        var index = 1;
        foreach (var item in receipt.Items)
        {
            var productName = string.IsNullOrWhiteSpace(item.ProductName)
                ? $"productId {item.ProductId}"
                : item.ProductName;

            builder.AppendLine($"{index}. {productName}");
            builder.AppendLine($"   Количество: {item.Quantity:0.###}");
            builder.AppendLine($"   Цена: {item.Price:0.00}");
            builder.AppendLine($"   Сумма: {item.LineTotal:0.00}");
            index++;
        }

        builder.AppendLine();
        builder.AppendLine($"Итого: {receipt.FinalAmount:0.00}");
        builder.AppendLine();
        builder.AppendLine("Подпись покупателя: ____________");
        builder.AppendLine("Подпись кассира: ____________");

        return builder.ToString();
    }
}
