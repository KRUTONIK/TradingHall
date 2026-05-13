using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace LoyaltyServer.Infrastructure.Persistence;

public sealed class LoyaltyDbContext : DbContext, ILoyaltyDbContext
{
    public LoyaltyDbContext(DbContextOptions<LoyaltyDbContext> options) : base(options)
    {
    }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<OfferPurchase> OfferPurchases => Set<OfferPurchase>();
    public DbSet<Cashier> Cashiers => Set<Cashier>();
    public DbSet<PurchaseProcessingState> PurchaseProcessingStates => Set<PurchaseProcessingState>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SmsChallenge> SmsChallenges => Set<SmsChallenge>();
    public DbSet<BonusOperation> BonusOperations => Set<BonusOperation>();

    public async Task<IDbContextTransaction?> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (!Database.IsRelational())
        {
            return null;
        }

        return await Database.BeginTransactionAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>().ToTable("customers");
        modelBuilder.Entity<Offer>().ToTable("offers");
        modelBuilder.Entity<Purchase>().ToTable("purchases");
        modelBuilder.Entity<OfferPurchase>().ToTable("offer_purchases");
        modelBuilder.Entity<Cashier>().ToTable("cashiers");
        modelBuilder.Entity<PurchaseProcessingState>().ToTable("purchase_processing_states");
        modelBuilder.Entity<InboxMessage>().ToTable("inbox_messages");
        modelBuilder.Entity<OutboxMessage>().ToTable("outbox_messages");
        modelBuilder.Entity<AuditLog>().ToTable("audit_logs");
        modelBuilder.Entity<SmsChallenge>().ToTable("sms_challenges");
        modelBuilder.Entity<BonusOperation>().ToTable("bonus_operations");

        modelBuilder.Entity<Customer>().HasIndex(x => x.Phone).IsUnique();
        modelBuilder.Entity<Offer>().HasIndex(x => x.Code).IsUnique();
        modelBuilder.Entity<Cashier>().HasIndex(x => x.Login).IsUnique();
        modelBuilder.Entity<InboxMessage>().HasIndex(x => x.MessageId).IsUnique();
        modelBuilder.Entity<InboxMessage>().HasIndex(x => x.Status);
        modelBuilder.Entity<OutboxMessage>().HasIndex(x => x.Status);
        modelBuilder.Entity<OutboxMessage>().HasIndex(x => x.CreatedAt);
        modelBuilder.Entity<SmsChallenge>().HasIndex(x => new { x.Phone, x.Purpose, x.Code });
        modelBuilder.Entity<BonusOperation>().HasIndex(x => new { x.CustomerId, x.CreatedAt });
        modelBuilder.Entity<BonusOperation>().HasIndex(x => x.PurchaseId);
        modelBuilder.Entity<BonusOperation>()
            .HasIndex(x => new { x.PurchaseId, x.OperationType })
            .IsUnique()
            .HasFilter("\"PurchaseId\" IS NOT NULL");

        modelBuilder.Entity<OfferPurchase>().HasKey(x => new { x.OfferId, x.PurchaseId });
        modelBuilder.Entity<PurchaseProcessingState>().HasKey(x => x.PurchaseId);

        modelBuilder.Entity<Customer>().Property(x => x.BonusBalance).HasPrecision(10, 2);
        modelBuilder.Entity<Offer>().Property(x => x.DiscountValue).HasPrecision(10, 2);
        modelBuilder.Entity<Offer>().Property(x => x.BonusValue).HasPrecision(10, 2);
        modelBuilder.Entity<Offer>().Property(x => x.MinReceiptAmount).HasPrecision(10, 2);
        modelBuilder.Entity<Purchase>().Property(x => x.SpentBonuses).HasPrecision(10, 2);
        modelBuilder.Entity<Purchase>().Property(x => x.EarnedBonuses).HasPrecision(10, 2);
        modelBuilder.Entity<BonusOperation>().Property(x => x.Amount).HasPrecision(10, 2);
        modelBuilder.Entity<BonusOperation>().Property(x => x.BalanceBefore).HasPrecision(10, 2);
        modelBuilder.Entity<BonusOperation>().Property(x => x.BalanceAfter).HasPrecision(10, 2);
    }
}
