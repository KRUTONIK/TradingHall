using LoyaltyServer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace LoyaltyServer.Application.Abstractions;

public interface ILoyaltyDbContext
{
    DbSet<Customer> Customers { get; }
    DbSet<Offer> Offers { get; }
    DbSet<Purchase> Purchases { get; }
    DbSet<OfferPurchase> OfferPurchases { get; }
    DbSet<Cashier> Cashiers { get; }
    DbSet<PurchaseProcessingState> PurchaseProcessingStates { get; }
    DbSet<InboxMessage> InboxMessages { get; }
    DbSet<OutboxMessage> OutboxMessages { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<SmsChallenge> SmsChallenges { get; }
    DbSet<BonusOperation> BonusOperations { get; }
    Task<IDbContextTransaction?> BeginTransactionAsync(CancellationToken cancellationToken = default);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
