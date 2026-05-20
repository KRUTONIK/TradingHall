namespace TradingHallERP.Application.Models;

public sealed record WorkflowResult(
    int ReceiptId,
    string Status,
    string Message,
    CouponPrintDto? CouponPrint = null,
    IReadOnlyCollection<CouponPrintDto>? CouponPrints = null)
{
    public WorkflowResult()
        : this(0, string.Empty, string.Empty)
    {
    }

    public bool Success => !string.IsNullOrWhiteSpace(Status);
    public int ErpReceiptId => ReceiptId;

    public IReadOnlyCollection<CouponPrintDto> CouponsToPrint
        => CouponPrints is { Count: > 0 }
            ? CouponPrints
            : CouponPrint is null
                ? Array.Empty<CouponPrintDto>()
                : new[] { CouponPrint };
}
