using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed record CashierProfileModel(string Login, string Role, DateTime ExpiresAt, string? ActorId = null, string? DisplayName = null);
