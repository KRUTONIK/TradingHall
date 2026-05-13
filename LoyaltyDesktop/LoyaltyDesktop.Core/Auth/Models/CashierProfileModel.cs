
namespace LoyaltyDesktop.Core.Auth.Models;

public sealed record CashierProfileModel(string Login, string Role, DateTime ExpiresAt, string? ActorId = null, string? DisplayName = null);
