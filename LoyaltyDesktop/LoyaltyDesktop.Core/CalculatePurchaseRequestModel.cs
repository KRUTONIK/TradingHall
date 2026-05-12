using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record CalculatePurchaseRequestModel(string DeviceCode, string? CustomerPhone, decimal InitialAmount, string? CouponCode, decimal RequestedBonuses, string WorkstationCode, IReadOnlyCollection<PurchaseItemInput> Items);
