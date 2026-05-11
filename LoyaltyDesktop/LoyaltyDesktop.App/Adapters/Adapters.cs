using System.Text;
using LoyaltyDesktop.Core;

namespace LoyaltyDesktop.App.Adapters;

public sealed class BufferedTerminalDisplayAdapter : ITerminalDisplayAdapter
{
    public string LastText { get; private set; } = string.Empty;
    public void ShowCustomerSummary(string text) => LastText = text;
    public void ShowPurchasePreview(string text) => LastText = text;
    public void ShowSuccessMessage(string text) => LastText = text;
    public void Clear() => LastText = string.Empty;
}

public sealed class ReceiptPrinterAdapter : IReceiptPrinterAdapter
{
    public string? LastPrintedText { get; private set; }

    public Task PrintCouponAsync(CouponModel coupon, CancellationToken cancellationToken)
    {
        LastPrintedText = BuildCouponText(coupon);
        return Task.CompletedTask;
    }

    public Task PrintCouponsAsync(IReadOnlyCollection<CouponModel> coupons, CancellationToken cancellationToken)
    {
        var sb = new StringBuilder();
        foreach (var coupon in coupons)
        {
            if (sb.Length > 0)
                sb.AppendLine();

            sb.Append(BuildCouponText(coupon));
        }

        LastPrintedText = sb.ToString();
        return Task.CompletedTask;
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
