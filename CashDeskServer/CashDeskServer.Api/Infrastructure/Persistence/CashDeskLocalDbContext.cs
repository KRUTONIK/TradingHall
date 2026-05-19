using CashDeskServer.Api.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace CashDeskServer.Api.Infrastructure.Persistence;

public sealed class CashDeskLocalDbContext : DbContext
{
    public CashDeskLocalDbContext(DbContextOptions<CashDeskLocalDbContext> options)
        : base(options)
    {
    }

    public DbSet<CashShiftEntity> CashShifts => Set<CashShiftEntity>();
    public DbSet<LocalReceiptEntity> LocalReceipts => Set<LocalReceiptEntity>();
    public DbSet<LocalReceiptItemEntity> LocalReceiptItems => Set<LocalReceiptItemEntity>();
    public DbSet<LocalReceiptPaymentEntity> LocalReceiptPayments => Set<LocalReceiptPaymentEntity>();
    public DbSet<ExternalPaymentEntity> ExternalPayments => Set<ExternalPaymentEntity>();
    public DbSet<LocalInvoiceEntity> LocalInvoices => Set<LocalInvoiceEntity>();
    public DbSet<LocalEmailReceiptLogEntity> LocalEmailReceiptLogs => Set<LocalEmailReceiptLogEntity>();
    public DbSet<SyncQueueItemEntity> SyncQueue => Set<SyncQueueItemEntity>();
    public DbSet<CashOperationLogEntity> CashOperationLogs => Set<CashOperationLogEntity>();
    public DbSet<ProcessedReceiptEventEntity> ProcessedReceiptEvents => Set<ProcessedReceiptEventEntity>();
    public DbSet<CachedProductEntity> CachedProducts => Set<CachedProductEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CashShiftEntity>(entity =>
        {
            entity.ToTable("cash_shifts");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.ShiftId).IsUnique();
            entity.Property(x => x.ShiftId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.CashierLogin).HasMaxLength(100);
            entity.Property(x => x.CashierName).HasMaxLength(200);
            entity.Property(x => x.WorkstationCode).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
        });

        modelBuilder.Entity<LocalReceiptEntity>(entity =>
        {
            entity.ToTable("local_receipts");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.LocalReceiptId).IsUnique();
            entity.HasIndex(x => x.ShiftId);
            entity.Property(x => x.LocalReceiptId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ShiftId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.CashierLogin).HasMaxLength(100);
            entity.Property(x => x.CashierName).HasMaxLength(200);
            entity.Property(x => x.WorkstationCode).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.CustomerPhone).HasMaxLength(50);
            entity.Property(x => x.PaymentType).HasMaxLength(50);
            entity.Property(x => x.FiscalStatus).HasMaxLength(50).IsRequired();
            entity.Property(x => x.FiscalNumber).HasMaxLength(100);
            entity.Property(x => x.FiscalDocumentNumber).HasMaxLength(100);
            entity.Property(x => x.FiscalSign).HasMaxLength(100);
            entity.Property(x => x.FiscalErrorMessage).HasMaxLength(500);
            entity.Property(x => x.CorrelationId).HasMaxLength(100);
            entity.Property(x => x.LastReceiptEventMessageId).HasMaxLength(100);
            entity.Property(x => x.SyncStatus).HasMaxLength(32).IsRequired();
            entity.Property(x => x.LastSyncError).HasMaxLength(1000);
            entity.HasMany(x => x.Items)
                .WithOne(x => x.Receipt)
                .HasForeignKey(x => x.LocalReceiptId)
                .HasPrincipalKey(x => x.LocalReceiptId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Payments)
                .WithOne(x => x.Receipt)
                .HasForeignKey(x => x.LocalReceiptId)
                .HasPrincipalKey(x => x.LocalReceiptId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.ExternalPayments)
                .WithOne(x => x.Receipt)
                .HasForeignKey(x => x.LocalReceiptId)
                .HasPrincipalKey(x => x.LocalReceiptId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LocalReceiptItemEntity>(entity =>
        {
            entity.ToTable("local_receipt_items");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.LocalReceiptId);
            entity.Property(x => x.LocalReceiptId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ProductName).HasMaxLength(300);
            entity.Property(x => x.Barcode).HasMaxLength(100);
        });

        modelBuilder.Entity<LocalReceiptPaymentEntity>(entity =>
        {
            entity.ToTable("local_receipt_payments");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.LocalReceiptId);
            entity.Property(x => x.LocalReceiptId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.PaymentType).HasMaxLength(50).IsRequired();
            entity.Property(x => x.CertificateCode).HasMaxLength(64);
            entity.Property(x => x.Amount).HasPrecision(10, 2);
            entity.Property(x => x.ReceivedAmount).HasPrecision(10, 2);
            entity.Property(x => x.ChangeAmount).HasPrecision(10, 2);
            entity.Property(x => x.BurnedAmount).HasPrecision(10, 2);
            entity.Property(x => x.ExternalProvider).HasMaxLength(50);
            entity.Property(x => x.ExternalPaymentId).HasMaxLength(100);
        });

        modelBuilder.Entity<ExternalPaymentEntity>(entity =>
        {
            entity.ToTable("external_payments");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.LocalReceiptId);
            entity.HasIndex(x => x.ProviderPaymentId).IsUnique();
            entity.Property(x => x.LocalReceiptId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(50).IsRequired();
            entity.Property(x => x.ProviderPaymentId).HasMaxLength(100).IsRequired();
            entity.Property(x => x.ProviderPaymentIntentId).HasMaxLength(100);
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(10, 2);
            entity.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            entity.Property(x => x.ConfirmationUrl).HasMaxLength(1000);
            entity.Property(x => x.LastError).HasMaxLength(1000);
        });

        modelBuilder.Entity<LocalInvoiceEntity>(entity =>
        {
            entity.ToTable("local_invoices");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.InvoiceNumber).IsUnique();
            entity.HasIndex(x => x.LocalReceiptId).IsUnique();
            entity.HasIndex(x => x.ShiftId);
            entity.Property(x => x.InvoiceNumber).HasMaxLength(64).IsRequired();
            entity.Property(x => x.LocalReceiptId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ShiftId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.CustomerPhone).HasMaxLength(50);
            entity.Property(x => x.CashierName).HasMaxLength(200);
            entity.Property(x => x.WorkstationCode).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.InvoiceText).IsRequired();
        });

        modelBuilder.Entity<LocalEmailReceiptLogEntity>(entity =>
        {
            entity.ToTable("local_email_receipt_logs");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.LocalReceiptId);
            entity.Property(x => x.LocalReceiptId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.CustomerEmail).HasMaxLength(200).IsRequired();
            entity.Property(x => x.DocumentType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.AttachmentFileName).HasMaxLength(255);
            entity.Property(x => x.MessageId).HasMaxLength(100);
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ErrorMessage).HasMaxLength(1000);
        });

        modelBuilder.Entity<SyncQueueItemEntity>(entity =>
        {
            entity.ToTable("sync_queue");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.LocalReceiptId, x.OperationType, x.Status });
            entity.Property(x => x.LocalReceiptId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.OperationType).HasMaxLength(100).IsRequired();
            entity.Property(x => x.PayloadJson).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.LastError).HasMaxLength(1000);
        });

        modelBuilder.Entity<CashOperationLogEntity>(entity =>
        {
            entity.ToTable("cash_operation_logs");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.OperationId).IsUnique();
            entity.HasIndex(x => x.CreatedAt);
            entity.HasIndex(x => x.OperationType);
            entity.HasIndex(x => x.ShiftId);
            entity.HasIndex(x => x.LocalReceiptId);
            entity.Property(x => x.OperationId).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ShiftId).HasMaxLength(64);
            entity.Property(x => x.LocalReceiptId).HasMaxLength(64);
            entity.Property(x => x.OperationType).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ActorLogin).HasMaxLength(100);
            entity.Property(x => x.ActorName).HasMaxLength(200);
            entity.Property(x => x.ActorRole).HasMaxLength(50);
            entity.Property(x => x.WorkstationCode).HasMaxLength(100);
            entity.Property(x => x.Description).HasMaxLength(500).IsRequired();
        });

        modelBuilder.Entity<ProcessedReceiptEventEntity>(entity =>
        {
            entity.ToTable("processed_receipt_events");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.MessageId).IsUnique();
            entity.Property(x => x.MessageId).HasMaxLength(100).IsRequired();
            entity.Property(x => x.CorrelationId).HasMaxLength(100);
            entity.Property(x => x.LocalReceiptId).HasMaxLength(64);
        });

        modelBuilder.Entity<CachedProductEntity>(entity =>
        {
            entity.ToTable("cached_products");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Barcode).IsUnique();
            entity.HasIndex(x => x.ErpProductId).IsUnique();
            entity.Property(x => x.Name).HasMaxLength(300).IsRequired();
            entity.Property(x => x.Barcode).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Price).HasPrecision(10, 2);
            entity.Property(x => x.Unit).HasMaxLength(32).IsRequired();
        });
    }
}
