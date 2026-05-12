using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

internal sealed class FakeReceiptPrinterAdapter : IReceiptPrinterAdapter
{
    public CouponModel? LastCoupon { get; private set; }
    public Task PrintCouponAsync(CouponModel coupon, CancellationToken cancellationToken) { LastCoupon = coupon; return Task.CompletedTask; }
}
