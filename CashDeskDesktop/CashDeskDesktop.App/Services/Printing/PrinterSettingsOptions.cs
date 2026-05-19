namespace CashDeskDesktop.App.Services.Printing;

public sealed class PrinterSettingsOptions
{
    public string? DefaultReceiptPrinterName { get; set; }
    public bool UseDefaultWindowsPrinter { get; set; } = true;
    public int PaperWidth { get; set; } = 280;
    public string FontName { get; set; } = "Consolas";
    public float FontSize { get; set; } = 9f;

    public string? GetPrinterName()
    {
        return UseDefaultWindowsPrinter ? null : DefaultReceiptPrinterName;
    }

    public string? GetPrinterNameForWarning()
    {
        if (!UseDefaultWindowsPrinter)
        {
            return DefaultReceiptPrinterName;
        }

        try
        {
            return new System.Drawing.Printing.PrinterSettings().PrinterName;
        }
        catch
        {
            return null;
        }
    }
}
