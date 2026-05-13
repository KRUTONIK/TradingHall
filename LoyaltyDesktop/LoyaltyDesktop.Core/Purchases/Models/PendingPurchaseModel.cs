
namespace LoyaltyDesktop.Core.Purchases.Models;

public sealed record PendingPurchaseModel(int ReceiptId, string DeviceCode, string WorkstationCode, decimal InitialAmount, IReadOnlyCollection<PurchaseItemInput> Items, DateTime ReceivedAtUtc);
