using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record CouponModel(string CouponCode, string Description, DateTime ExpiresAt);
