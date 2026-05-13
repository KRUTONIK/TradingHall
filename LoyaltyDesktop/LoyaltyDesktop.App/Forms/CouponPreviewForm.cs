using LoyaltyDesktop.Core;

namespace LoyaltyDesktop.App.Forms;

public partial class CouponPreviewForm : Form
{
    public CouponPreviewForm(CouponModel coupon, string? preview)
        : this(new[] { coupon }, preview)
    {
    }

    public CouponPreviewForm(IReadOnlyCollection<CouponModel> coupons, string? preview)
    {
        InitializeComponent();
        var orderedCoupons = coupons.OrderBy(x => x.ExpiresAt).ThenBy(x => x.CouponCode).ToList();
        labelCode.Text = string.Join(", ", orderedCoupons.Select(x => x.CouponCode));
        labelDescription.Text = orderedCoupons.Count == 1
            ? orderedCoupons[0].Description
            : $"Купонов к печати: {orderedCoupons.Count}";
        labelExpires.Text = orderedCoupons.Count == 0
            ? "—"
            : orderedCoupons.Min(x => x.ExpiresAt).ToString("dd.MM.yyyy");
        textBoxPreview.Text = preview ?? string.Empty;
    }
}
