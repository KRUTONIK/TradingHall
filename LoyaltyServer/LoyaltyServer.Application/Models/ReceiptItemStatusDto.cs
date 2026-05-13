namespace LoyaltyServer.Application.Models;

public sealed record ReceiptItemStatusDto(int ProductId, decimal Quantity, decimal Price);
