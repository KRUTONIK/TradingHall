using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Concurrency;
using LoyaltyServer.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class LoyaltyOutboxAndIdempotencyTests
{
    [Fact]
    public async Task Outbox_publisher_should_persist_pending_message_in_database()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var publisher = new OutboxMessagePublisher(db);

        await publisher.PublishAsync(
            "loyalty.erp.events",
            "loyalty.confirmed",
            "ReceiptConfirmedEvent",
            "corr-1",
            "WS-01",
            "{\"receiptId\":1}",
            CancellationToken.None);

        var message = await db.OutboxMessages.SingleAsync();
        Assert.Equal("Pending", message.Status);
        Assert.Equal("loyalty.erp.events", message.Exchange);
        Assert.Equal("loyalty.confirmed", message.RoutingKey);
        Assert.Equal("ReceiptConfirmedEvent", message.MessageType);
        Assert.Equal("corr-1", message.CorrelationId);
        Assert.Equal("WS-01", message.WorkstationCode);
        Assert.Null(message.ProcessedAt);
    }

    [Fact]
    public void Loyalty_model_should_have_bonus_operation_idempotency_index()
    {
        using var db = UnitTestContexts.CreateLoyaltyDb();

        var entityType = db.Model.FindEntityType(typeof(BonusOperation));
        Assert.NotNull(entityType);

        var index = entityType!.GetIndexes().SingleOrDefault(x =>
            x.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(BonusOperation.PurchaseId), nameof(BonusOperation.OperationType) }));

        Assert.NotNull(index);
        Assert.True(index!.IsUnique);
    }

    [Fact]
    public async Task Confirm_called_twice_should_not_duplicate_purchase_bonus_operations()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001001", Name = "Иван", BonusBalance = 100m, CreatedAt = DateTime.UtcNow });
        db.Purchases.Add(new Purchase { Id = 101, CustomerId = 1, CashierId = 1, SpentBonuses = 20m, EarnedBonuses = 10m, CreatedAt = DateTime.UtcNow });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 101, Status = "Calculated", CorrelationId = "corr", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var publisher = new FakeLoyaltyPublisher();
        var service = new LoyaltyWorkflowService(db, publisher, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        await service.HandleConfirmAsync("corr-1", new ConfirmReceiptCommand(101, "WS-01"), CancellationToken.None);
        await service.HandleConfirmAsync("corr-2", new ConfirmReceiptCommand(101, "WS-01"), CancellationToken.None);

        var operations = await db.BonusOperations.Where(x => x.PurchaseId == 101).ToListAsync();
        Assert.Equal(2, operations.Count);
        Assert.Equal(1, operations.Count(x => x.OperationType == "Redeem"));
        Assert.Equal(1, operations.Count(x => x.OperationType == "Accrual"));
        Assert.Equal(90m, db.Customers.Single().BonusBalance);
        Assert.Equal(2, publisher.Messages.Count);
    }

    [Fact]
    public async Task Rollback_called_twice_should_not_duplicate_compensation_bonus_operations()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001002", Name = "Иван", BonusBalance = 90m, CreatedAt = DateTime.UtcNow });
        db.Purchases.Add(new Purchase { Id = 102, CustomerId = 1, CashierId = 1, SpentBonuses = 20m, EarnedBonuses = 10m, CreatedAt = DateTime.UtcNow });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 102, Status = "Confirmed", CorrelationId = "corr", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        db.BonusOperations.AddRange(
            new BonusOperation { Id = Guid.NewGuid(), CustomerId = 1, PurchaseId = 102, OperationType = "Redeem", Amount = -20m, BalanceBefore = 100m, BalanceAfter = 80m, Source = "Purchase", Description = "Списание", CreatedAt = DateTime.UtcNow },
            new BonusOperation { Id = Guid.NewGuid(), CustomerId = 1, PurchaseId = 102, OperationType = "Accrual", Amount = 10m, BalanceBefore = 80m, BalanceAfter = 90m, Source = "Purchase", Description = "Начисление", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var publisher = new FakeLoyaltyPublisher();
        var service = new LoyaltyWorkflowService(db, publisher, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        await service.HandleRollbackAsync("corr-1", new RollbackReceiptCommand(102, "WS-01", "Возврат"), CancellationToken.None);
        await service.HandleRollbackAsync("corr-2", new RollbackReceiptCommand(102, "WS-01", "Повторный возврат"), CancellationToken.None);

        var operations = await db.BonusOperations.Where(x => x.PurchaseId == 102).ToListAsync();
        Assert.Equal(4, operations.Count);
        Assert.Equal(1, operations.Count(x => x.OperationType == "RedeemRollback"));
        Assert.Equal(1, operations.Count(x => x.OperationType == "AccrualRollback"));
        Assert.Equal(100m, db.Customers.Single().BonusBalance);
        Assert.Equal(2, publisher.Messages.Count);
    }
}
