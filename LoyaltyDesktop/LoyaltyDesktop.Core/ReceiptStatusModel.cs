using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record ReceiptStatusModel(int Id, string Status, string DeviceCode, decimal InitialAmount, decimal FinalAmount, decimal RequestedBonuses, string? CustomerPhoneSnapshot, string? TerminalInfoJson, string? CouponPrintJson);
