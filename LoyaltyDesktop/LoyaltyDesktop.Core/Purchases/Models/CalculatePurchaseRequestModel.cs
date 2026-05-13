
namespace LoyaltyDesktop.Core.Purchases.Models;

public sealed record CalculatePurchaseRequestModel(string DeviceCode, string? CustomerPhone, decimal InitialAmount, string? CouponCode, decimal RequestedBonuses, string WorkstationCode, IReadOnlyCollection<PurchaseItemInput> Items);
