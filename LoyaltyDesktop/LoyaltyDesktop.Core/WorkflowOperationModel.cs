using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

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
