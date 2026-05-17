using System.Diagnostics;
using System.Drawing.Printing;

namespace CashDeskDesktop.App.Services.Printing;

public sealed class WindowsReceiptPrinterService : IReceiptPrinterService
{
    private readonly PrinterSettingsOptions _settings;

    public WindowsReceiptPrinterService(PrinterSettingsOptions settings)
    {
        _settings = settings;
    }

    public IReadOnlyList<string> GetInstalledPrinters()
    {
        return PrinterSettings.InstalledPrinters
            .Cast<string>()
            .OrderBy(x => x)
            .ToList();
    }

    public Task CheckPrinterAsync(string? printerName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ResolvePrinter(printerName);
        return Task.CompletedTask;
    }

    public Task PrintReceiptAsync(ReceiptPrintModel receipt, string? printerName, CancellationToken cancellationToken)
    {
        var text = ReceiptPrintFormatter.FormatReceipt(receipt);
        var documentName = $"CashDesk receipt {receipt.LocalReceiptId}";
        Log(
            $"Печать чека: localReceiptId={receipt.LocalReceiptId}, erpReceiptId={receipt.ErpReceiptId}, documentName={documentName}");
        return PrintTextAsync(text, documentName, "чека", printerName, cancellationToken);
    }

    public Task PrintInvoiceAsync(InvoicePrintModel invoice, string? printerName, CancellationToken cancellationToken)
    {
        var text = ReceiptPrintFormatter.FormatInvoice(invoice);
        var documentName = $"CashDesk invoice {invoice.InvoiceNumber}";
        Log($"Печать накладной: invoiceNumber={invoice.InvoiceNumber}, documentName={documentName}");
        return PrintTextAsync(text, documentName, "накладной", printerName, cancellationToken);
    }

    public Task PrintTestPageAsync(string? printerName, CancellationToken cancellationToken)
    {
        return PrintTextAsync(
            "Тест печати CashDesk",
            "CashDesk test print",
            "тестовой страницы",
            printerName,
            cancellationToken);
    }

    public static bool IsMicrosoftPrintToPdf(string? printerName)
    {
        return !string.IsNullOrWhiteSpace(printerName)
            && printerName.Contains("Microsoft Print to PDF", StringComparison.OrdinalIgnoreCase);
    }

    public static string? GetPrinterWarning(string? printerName)
    {
        return IsMicrosoftPrintToPdf(printerName)
            ? "Выбран Microsoft Print to PDF. Чек будет сохранён в PDF, а не отправлен на физический принтер."
            : null;
    }

    private Task PrintTextAsync(
        string text,
        string documentName,
        string documentKind,
        string? printerName,
        CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var printer = ResolvePrinter(printerName);
            var lines = text.Replace("\r\n", "\n").Split('\n');
            var currentLine = 0;

            Log($"Печать {documentKind}: выбранный принтер = {printer.ResolvedPrinterName}");
            Log($"Печать {documentKind}: используется принтер по умолчанию = {printer.UsesDefaultPrinter}");
            Log($"Печать {documentKind}: доступные принтеры = {printer.InstalledPrintersText}");
            Log($"Печать {documentKind}: принтер найден в InstalledPrinters = true");

            var printerWarning = GetPrinterWarning(printer.ResolvedPrinterName);
            if (!string.IsNullOrWhiteSpace(printerWarning))
            {
                Log($"Печать {documentKind}: {printerWarning}");
            }

            using var font = new Font(
                string.IsNullOrWhiteSpace(_settings.FontName) ? "Consolas" : _settings.FontName,
                _settings.FontSize <= 0 ? 9f : _settings.FontSize);
            using var document = new PrintDocument
            {
                DocumentName = documentName,
                PrintController = new StandardPrintController()
            };
            ConfigurePrinterSettingsForQueue(document, printer.ResolvedPrinterName);

            document.DefaultPageSettings.Margins = new Margins(10, 10, 10, 10);
            if (_settings.PaperWidth > 0)
            {
                document.DefaultPageSettings.PaperSize = new PaperSize("Receipt", _settings.PaperWidth, 1100);
            }

            document.PrintPage += (_, e) =>
            {
                if (e.Graphics is null)
                {
                    return;
                }

                var lineHeight = font.GetHeight(e.Graphics) + 2;
                var y = (float)e.MarginBounds.Top;

                while (currentLine < lines.Length)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (y + lineHeight > e.MarginBounds.Bottom)
                    {
                        e.HasMorePages = true;
                        return;
                    }

                    e.Graphics.DrawString(lines[currentLine], font, Brushes.Black, e.MarginBounds.Left, y);
                    y += lineHeight;
                    currentLine++;
                }

                e.HasMorePages = false;
            };

            try
            {
                Log(
                    $"Печать {documentKind}: PrinterName={document.PrinterSettings.PrinterName}, " +
                    $"PrintToFile={document.PrinterSettings.PrintToFile}, " +
                    $"PrintFileName={FormatPrintFileName(document.PrinterSettings.PrintFileName)}, " +
                    $"DocumentName={document.DocumentName}");
                Log($"Печать {documentKind}: отправляем документ в очередь");
                document.Print();
                Log($"Печать {documentKind}: PrintDocument.Print() выполнен без исключения");
                Log($"Чек отправлен в очередь печати. Printer={printer.ResolvedPrinterName}, Document={documentName}");
            }
            catch (Exception ex)
            {
                Log(ex.ToString());
                throw new InvalidOperationException($"Не удалось отправить чек на печать: {ex.Message}", ex);
            }
        }, cancellationToken);
    }

    public static void ConfigurePrinterSettingsForQueue(PrintDocument document, string printerName)
    {
        document.PrinterSettings.PrinterName = printerName;
        document.PrinterSettings.PrintToFile = false;
    }

    private PrinterResolution ResolvePrinter(string? printerName)
    {
        var installedPrinters = GetInstalledPrinters();
        var selectedPrinter = string.IsNullOrWhiteSpace(printerName)
            ? new PrinterSettings().PrinterName
            : printerName.Trim();
        var usesDefaultPrinter = string.IsNullOrWhiteSpace(printerName);

        Log($"Печать чека: выбранный принтер из настроек = {printerName ?? "<по умолчанию>"}");
        Log($"Печать чека: используется принтер по умолчанию = {usesDefaultPrinter}");
        Log($"Печать чека: список доступных принтеров = {string.Join(", ", installedPrinters)}");

        if (string.IsNullOrWhiteSpace(selectedPrinter))
        {
            throw new InvalidOperationException("Принтер не выбран и принтер по умолчанию не найден");
        }

        var isInstalled = installedPrinters.Any(x => string.Equals(x, selectedPrinter, StringComparison.OrdinalIgnoreCase));
        Log($"Печать чека: принтер найден в InstalledPrinters = {isInstalled}");
        if (!isInstalled)
        {
            throw new InvalidOperationException("Выбранный принтер не найден. Выберите другой принтер в настройках.");
        }

        var settings = new PrinterSettings { PrinterName = selectedPrinter };
        if (!settings.IsValid)
        {
            throw new InvalidOperationException("Очередь печати недоступна");
        }

        return new PrinterResolution(
            selectedPrinter,
            usesDefaultPrinter,
            string.Join(", ", installedPrinters));
    }

    private static void Log(string message)
    {
        Debug.WriteLine(message);
        Console.WriteLine(message);
    }

    private static string FormatPrintFileName(string? printFileName)
    {
        return string.IsNullOrWhiteSpace(printFileName) ? "-" : printFileName;
    }

    private sealed record PrinterResolution(
        string ResolvedPrinterName,
        bool UsesDefaultPrinter,
        string InstalledPrintersText);
}
