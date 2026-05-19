using TradingHallERP.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace TradingHallERP.Application.Abstractions;

public interface IErpDbContext
{
    DbSet<Cashier> Cashiers { get; }
    DbSet<Category> Categories { get; }
    DbSet<Product> Products { get; }
    DbSet<GiftCertificate> GiftCertificates { get; }
    DbSet<Receipt> Receipts { get; }
    DbSet<ReceiptItem> ReceiptItems { get; }
    DbSet<ReceiptPayment> ReceiptPayments { get; }
    DbSet<Workstation> Workstations { get; }
    DbSet<ReceiptWorkflowState> ReceiptWorkflowStates { get; }
    DbSet<InboxMessage> InboxMessages { get; }
    DbSet<AuditLog> AuditLogs { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
