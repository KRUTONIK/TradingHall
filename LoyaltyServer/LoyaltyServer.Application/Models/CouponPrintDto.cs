namespace LoyaltyServer.Application.Models;

public sealed record CouponPrintDto(string CouponCode, string Description, DateTime ExpiresAt);
