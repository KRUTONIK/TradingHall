using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record PurchaseLoyaltyResultModel(int ReceiptId, string Status, decimal FinalAmount, decimal SpentBonuses, decimal EarnedBonuses, decimal DiscountAmount, TerminalInfoModel? TerminalInfo, CouponModel? CouponPrint, IReadOnlyCollection<int> AppliedOfferIds);
