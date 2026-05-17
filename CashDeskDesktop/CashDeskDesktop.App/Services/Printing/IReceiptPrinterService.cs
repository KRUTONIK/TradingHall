namespace CashDeskDesktop.App.Services.Printing;

public interface IReceiptPrinterService
{
    IReadOnlyList<string> GetInstalledPrinters();
    Task PrintReceiptAsync(ReceiptPrintModel receipt, string? printerName, CancellationToken cancellationToken);
    Task PrintInvoiceAsync(InvoicePrintModel invoice, string? printerName, CancellationToken cancellationToken);
    Task PrintTestPageAsync(string? printerName, CancellationToken cancellationToken);
    Task CheckPrinterAsync(string? printerName, CancellationToken cancellationToken);
}
