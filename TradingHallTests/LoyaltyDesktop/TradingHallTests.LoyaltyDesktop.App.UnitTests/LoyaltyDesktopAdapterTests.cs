using LoyaltyDesktop.App.Adapters;
using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.App.UnitTests;

public sealed class LoyaltyDesktopAdapterTests
{
    [Fact]
    public void BufferedTerminalDisplayAdapter_ShouldKeepLastTextAndClear()
    {
        var display = new BufferedTerminalDisplayAdapter();

        display.ShowCustomerSummary("Клиент: Анна");
        Assert.Equal("Клиент: Анна", display.LastText);

        display.ShowPurchasePreview("К оплате: 100 руб.");
        Assert.Equal("К оплате: 100 руб.", display.LastText);

        display.Clear();
        Assert.Equal(string.Empty, display.LastText);
    }

    [Fact]
    public async Task ReceiptPrinterAdapter_ShouldBuildReadableCouponText()
    {
        var printer = new ReceiptPrinterAdapter();
        var coupon = new CouponModel("WELCOME100", "Скидка 100 руб.", new DateTime(2026, 6, 1));

        await printer.PrintCouponAsync(coupon, CancellationToken.None);

        Assert.Contains("Код: WELCOME100", printer.LastPrintedText);
        Assert.Contains("Скидка 100 руб.", printer.LastPrintedText);
        Assert.Contains("01.06.2026", printer.LastPrintedText);
    }
}
