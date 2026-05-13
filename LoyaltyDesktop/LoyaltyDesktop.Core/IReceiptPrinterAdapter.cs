using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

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
