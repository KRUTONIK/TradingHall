
namespace LoyaltyDesktop.Core.Purchases.Models;

public sealed record WorkflowOperationModel(
    int ReceiptId,
    string Status,
    string Message,
    CouponModel? CouponPrint = null,
    IReadOnlyCollection<CouponModel>? CouponPrints = null)
{
    public IReadOnlyCollection<CouponModel> CouponsToPrint
        => CouponPrints is { Count: > 0 }
            ? CouponPrints
            : CouponPrint is null
                ? Array.Empty<CouponModel>()
                : new[] { CouponPrint };
}
