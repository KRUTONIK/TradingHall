
namespace LoyaltyDesktop.Core.Purchases.Models;

public sealed record OperationMessageModel(string Status, string? Target, int ExpiresInSeconds = 0);
