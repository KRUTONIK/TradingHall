namespace LoyaltyServer.Application.Models;

public sealed record ProductReferenceDto(int Id, string Name, int CategoryId, decimal Price);
