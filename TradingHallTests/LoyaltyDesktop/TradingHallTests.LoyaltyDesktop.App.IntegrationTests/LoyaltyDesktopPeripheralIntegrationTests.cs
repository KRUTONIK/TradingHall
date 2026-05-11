using LoyaltyDesktop.App.Adapters;
using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.App.IntegrationTests;

public sealed class LoyaltyDesktopPeripheralIntegrationTests
{
    [Fact]
    public async Task PrinterAdapter_ShouldPrintSeveralCouponsSeparatedByBlankLine()
    {
        var printer = new ReceiptPrinterAdapter();
        var coupons = new[]
        {
            new CouponModel("A100", "Первый купон", DateTime.Today.AddDays(1)),
            new CouponModel("B200", "Второй купон", DateTime.Today.AddDays(2))
        };

        await printer.PrintCouponsAsync(coupons, CancellationToken.None);

        Assert.Contains("Код: A100", printer.LastPrintedText);
        Assert.Contains("Код: B200", printer.LastPrintedText);
        Assert.Contains(Environment.NewLine + Environment.NewLine, printer.LastPrintedText);
    }

    [Fact]
    public void DisplayAndPrinterAdapters_ShouldImplementCoreAbstractions()
    {
        Assert.IsAssignableFrom<ITerminalDisplayAdapter>(new BufferedTerminalDisplayAdapter());
        Assert.IsAssignableFrom<IReceiptPrinterAdapter>(new ReceiptPrinterAdapter());
    }
}
