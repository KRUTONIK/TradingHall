using LoyaltyDesktop.Core;
using System.Text;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

internal sealed class DesktopPrinter : IReceiptPrinterAdapter
{
    public CouponModel? LastCoupon { get; private set; }
    public Task PrintCouponAsync(CouponModel coupon, CancellationToken cancellationToken) { LastCoupon = coupon; return Task.CompletedTask; }
}
