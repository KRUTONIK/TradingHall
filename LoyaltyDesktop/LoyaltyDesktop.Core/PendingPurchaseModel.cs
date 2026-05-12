using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record PendingPurchaseModel(int ReceiptId, string DeviceCode, string WorkstationCode, decimal InitialAmount, IReadOnlyCollection<PurchaseItemInput> Items, DateTime ReceivedAtUtc);
