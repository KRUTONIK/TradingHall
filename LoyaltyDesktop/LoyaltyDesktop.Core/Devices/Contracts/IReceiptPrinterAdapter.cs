
namespace LoyaltyDesktop.Core.Devices.Contracts;

public interface IReceiptPrinterAdapter
{
    Task PrintCouponAsync(CouponModel coupon, CancellationToken cancellationToken);

    async Task PrintCouponsAsync(IReadOnlyCollection<CouponModel> coupons, CancellationToken cancellationToken)
    {
        foreach (var coupon in coupons)
        {
            await PrintCouponAsync(coupon, cancellationToken);
        }
    }
}
