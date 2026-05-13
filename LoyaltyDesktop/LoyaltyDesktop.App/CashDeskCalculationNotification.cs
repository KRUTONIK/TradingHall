using System.Text;
using System.Text.Json;
using LoyaltyDesktop.Core;
using RabbitMQ.Client;

namespace LoyaltyDesktop.App;

public sealed record CashDeskCalculationNotification(
    int ClientReceiptId,
    int ErpReceiptId,
    string WorkstationCode,
    string DeviceCode,
    decimal InitialAmount,
    decimal FinalAmount,
    decimal DiscountAmount,
    decimal SpentBonuses,
    decimal EarnedBonuses,
    IReadOnlyCollection<PurchaseItemInput> Items,
    IReadOnlyCollection<int> AppliedOfferIds,
    CouponModel? CouponPrint,
    TerminalInfoModel? TerminalInfo,
    DateTime CreatedAtUtc);
