namespace LoyaltyServer.Application.Models;

public sealed record TerminalInfoDto(
    string? CustomerName,
    string? CustomerPhone,
    decimal BonusBalance,
    string Message);
