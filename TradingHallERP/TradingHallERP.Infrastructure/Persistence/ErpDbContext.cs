using TradingHallERP.Application.Abstractions;
using TradingHallERP.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace TradingHallERP.Infrastructure.Persistence;

public sealed class ErpDbContext : DbContext, IErpDbContext
{
    public ErpDbContext(DbContextOptions<ErpDbContext> options) : base(options)
    {
    }

    public DbSet<Cashier> Cashiers => Set<Cashier>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<GiftCertificate> GiftCertificates => Set<GiftCertificate>();
    public DbSet<Receipt> Receipts => Set<Receipt>();
    public DbSet<ReceiptItem> ReceiptItems => Set<ReceiptItem>();
    public DbSet<ReceiptPayment> ReceiptPayments => Set<ReceiptPayment>();
    public DbSet<Workstation> Workstations => Set<Workstation>();
    public DbSet<ReceiptWorkflowState> ReceiptWorkflowStates => Set<ReceiptWorkflowState>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Cashier>().ToTable("cashiers");
        modelBuilder.Entity<Category>().ToTable("categories");
        modelBuilder.Entity<Product>().ToTable("products");
        modelBuilder.Entity<GiftCertificate>().ToTable("gift_certificates");
        modelBuilder.Entity<Receipt>().ToTable("receipts");
        modelBuilder.Entity<ReceiptItem>().ToTable("receipt_items");
        modelBuilder.Entity<ReceiptPayment>().ToTable("receipt_payments");
        modelBuilder.Entity<Workstation>().ToTable("workstations");
        modelBuilder.Entity<ReceiptWorkflowState>().ToTable("receipt_workflow_states");
        modelBuilder.Entity<InboxMessage>().ToTable("inbox_messages");
        modelBuilder.Entity<AuditLog>().ToTable("audit_logs");

        modelBuilder.Entity<Cashier>().HasIndex(x => x.Login).IsUnique();
        modelBuilder.Entity<Product>().HasIndex(x => x.Name);
        modelBuilder.Entity<Product>().HasIndex(x => x.Barcode).IsUnique();
        modelBuilder.Entity<GiftCertificate>().HasIndex(x => x.Code).IsUnique();
        modelBuilder.Entity<Workstation>().HasIndex(x => x.WorkstationCode).IsUnique();
        modelBuilder.Entity<InboxMessage>().HasIndex(x => x.MessageId).IsUnique();
        modelBuilder.Entity<ReceiptWorkflowState>().HasKey(x => x.ReceiptId);
        modelBuilder.Entity<Receipt>().HasIndex(x => x.SourceLocalReceiptId).IsUnique();

        modelBuilder.Entity<ReceiptItem>().HasKey(x => new { x.ReceiptId, x.ProductId });
        modelBuilder.Entity<Receipt>()
            .Property(x => x.InitialAmount).HasPrecision(10, 2);
        modelBuilder.Entity<Receipt>()
            .Property(x => x.FinalAmount).HasPrecision(10, 2);
        modelBuilder.Entity<Receipt>()
            .Property(x => x.RequestedBonuses).HasPrecision(10, 2);
        modelBuilder.Entity<Receipt>()
            .Property(x => x.SourceLocalReceiptId).HasMaxLength(100);
        modelBuilder.Entity<Product>()
            .Property(x => x.Price).HasPrecision(10, 2);
        modelBuilder.Entity<Product>()
            .Property(x => x.Barcode).HasMaxLength(100);
        modelBuilder.Entity<GiftCertificate>()
            .Property(x => x.Code).HasMaxLength(64);
        modelBuilder.Entity<GiftCertificate>()
            .Property(x => x.Status).HasMaxLength(32);
        modelBuilder.Entity<GiftCertificate>()
            .Property(x => x.LastReceiptId).HasMaxLength(100);
        modelBuilder.Entity<GiftCertificate>()
            .Property(x => x.InitialAmount).HasPrecision(10, 2);
        modelBuilder.Entity<GiftCertificate>()
            .Property(x => x.Balance).HasPrecision(10, 2);
        modelBuilder.Entity<ReceiptItem>()
            .Property(x => x.Price).HasPrecision(10, 2);
        modelBuilder.Entity<ReceiptItem>()
            .Property(x => x.Quantity).HasPrecision(10, 3);
        modelBuilder.Entity<ReceiptPayment>()
            .Property(x => x.Amount).HasPrecision(10, 2);
        modelBuilder.Entity<ReceiptPayment>()
            .Property(x => x.PaymentType).HasMaxLength(32);
        modelBuilder.Entity<ReceiptPayment>()
            .Property(x => x.CertificateCode).HasMaxLength(64);
        modelBuilder.Entity<ReceiptPayment>()
            .Property(x => x.ExternalProvider).HasMaxLength(50);
        modelBuilder.Entity<ReceiptPayment>()
            .Property(x => x.ExternalPaymentId).HasMaxLength(100);
        modelBuilder.Entity<ReceiptPayment>()
            .HasOne(x => x.Receipt)
            .WithMany(x => x.Payments)
            .HasForeignKey(x => x.ReceiptId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
