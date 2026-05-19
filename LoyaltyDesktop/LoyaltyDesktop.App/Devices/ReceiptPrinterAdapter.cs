using System.Drawing;
using System.Drawing.Printing;
using System.Text;

namespace LoyaltyDesktop.App.Devices;

public sealed class ReceiptPrinterAdapter : IReceiptPrinterAdapter
{
    private const int PrintableAreaPadding = 10;
    private readonly string? _printerName;
    private readonly string _fontName;
    private readonly float _fontSize;

    public ReceiptPrinterAdapter(DesktopClientOptions? options = null)
    {
        _printerName = string.IsNullOrWhiteSpace(options?.ReceiptPrinterName)
            ? null
            : options.ReceiptPrinterName.Trim();
        _fontName = string.IsNullOrWhiteSpace(options?.ReceiptPrinterFontName)
            ? "Consolas"
            : options.ReceiptPrinterFontName.Trim();
        _fontSize = options?.ReceiptPrinterFontSize > 0
            ? options.ReceiptPrinterFontSize
            : 10f;
    }

    public string? LastPrintedText { get; private set; }

    public Task PrintCouponAsync(CouponModel coupon, CancellationToken cancellationToken)
    {
        return PrintCouponsAsync(new[] { coupon }, cancellationToken);
    }

    public Task PrintCouponsAsync(IReadOnlyCollection<CouponModel> coupons, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(coupons);

        var text = BuildCouponsText(coupons);
        LastPrintedText = text;

        if (string.IsNullOrWhiteSpace(text))
            return Task.CompletedTask;

        cancellationToken.ThrowIfCancellationRequested();
        SendTextToPrinter(text, cancellationToken);
        return Task.CompletedTask;
    }

    private void SendTextToPrinter(string text, CancellationToken cancellationToken)
    {
        using var document = new PrintDocument
        {
            DocumentName = "Купоны лояльности"
        };

        if (!string.IsNullOrWhiteSpace(_printerName))
            document.PrinterSettings.PrinterName = _printerName;

        if (!document.PrinterSettings.IsValid)
        {
            var printer = string.IsNullOrWhiteSpace(_printerName)
                ? "принтер по умолчанию"
                : $"принтер '{_printerName}'";
            throw new InvalidOperationException($"Не найден или недоступен {printer}.");
        }

        document.PrintController = new StandardPrintController();
        document.DefaultPageSettings.Margins = new Margins(5, 5, 5, 5);

        using var font = new Font(_fontName, _fontSize, FontStyle.Regular, GraphicsUnit.Point);
        var remainingText = text;

        document.PrintPage += (sender, e) =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var bounds = e.MarginBounds;
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                bounds = new Rectangle(
                    PrintableAreaPadding,
                    PrintableAreaPadding,
                    e.PageBounds.Width - PrintableAreaPadding * 2,
                    e.PageBounds.Height - PrintableAreaPadding * 2);
            }

            e.Graphics.MeasureString(
                remainingText,
                font,
                new SizeF(bounds.Width, bounds.Height),
                StringFormat.GenericTypographic,
                out var charactersFitted,
                out var linesFilled);

            var boundsF = new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height);
            e.Graphics.DrawString(
                remainingText,
                font,
                Brushes.Black,
                boundsF,
                StringFormat.GenericTypographic);

            if (charactersFitted > 0 && charactersFitted < remainingText.Length)
            {
                remainingText = remainingText[charactersFitted..];
                e.HasMorePages = true;
            }
            else
            {
                remainingText = string.Empty;
                e.HasMorePages = false;
            }
        };

        document.Print();
    }

    private static string BuildCouponsText(IReadOnlyCollection<CouponModel> coupons)
    {
        var sb = new StringBuilder();
        foreach (var coupon in coupons.OrderBy(x => x.ExpiresAt).ThenBy(x => x.CouponCode))
        {
            if (sb.Length > 0)
            {
                sb.AppendLine();
                sb.AppendLine(new string('-', 32));
                sb.AppendLine();
            }

            sb.Append(BuildCouponText(coupon));
        }

        return sb.ToString();
    }

    private static string BuildCouponText(CouponModel coupon)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== КУПОН ===");
        sb.AppendLine($"Код: {coupon.CouponCode}");
        sb.AppendLine($"Описание: {coupon.Description}");
        sb.AppendLine($"Действует до: {coupon.ExpiresAt:dd.MM.yyyy}");
        return sb.ToString();
    }
}
