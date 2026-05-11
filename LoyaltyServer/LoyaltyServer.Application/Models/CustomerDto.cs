namespace LoyaltyServer.Application.Models;

public sealed record CustomerDto(int Id, string Phone, string Name, decimal BonusBalance);
