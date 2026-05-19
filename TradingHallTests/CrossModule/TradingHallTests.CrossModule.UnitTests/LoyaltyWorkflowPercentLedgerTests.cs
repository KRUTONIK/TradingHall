using System.Text.Json;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Concurrency;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class LoyaltyWorkflowPercentLedgerTests
{
    [Fact]
    public async Task Calculate_should_apply_percent_discount_and_percent_bonus_from_all_receipt_base()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, bonusBalance: 0m);
        SeedOffer(db, new Offer
        {
            Id = 1,
            StatusType = "Active",
            Name = "10% скидка и 5% бонусами",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(1),
            DiscountType = "Percent",
            DiscountValue = 10m,
            BonusAccrualType = "Percent",
            BonusValue = 5m,
            Applicability = "AllReceipt",
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var result = await CalculateAsync(db, 1000m, requestedBonuses: 0m, null,
            new[] { new SaleItemDto(10, 2m, 250m, 1), new SaleItemDto(20, 1m, 500m, 2) });

        Assert.Equal(100m, result.DiscountAmount);
        Assert.Equal(50m, result.EarnedBonuses);
        Assert.Equal(900m, result.FinalAmount);
    }

    [Fact]
    public async Task Calculate_should_apply_percent_discount_only_to_product_base()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, bonusBalance: 0m);
        SeedOffer(db, new Offer
        {
            Id = 2,
            StatusType = "Active",
            Name = "25% на товар",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(1),
            DiscountType = "Percent",
            DiscountValue = 25m,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = "Product",
            TargetProductId = 20,
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var result = await CalculateAsync(db, 900m, requestedBonuses: 0m, null,
            new[] { new SaleItemDto(10, 1m, 300m, 1), new SaleItemDto(20, 2m, 300m, 2) });

        Assert.Equal(150m, result.DiscountAmount);
        Assert.Equal(750m, result.FinalAmount);
    }

    [Fact]
    public async Task Calculate_should_apply_percent_bonus_only_to_category_base()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, bonusBalance: 0m);
        SeedOffer(db, new Offer
        {
            Id = 3,
            StatusType = "Active",
            Name = "7% бонусами на категорию",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(1),
            DiscountType = "Fixed",
            DiscountValue = 0m,
            BonusAccrualType = "Percent",
            BonusValue = 7m,
            Applicability = "Category",
            TargetCategoryId = 5,
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var result = await CalculateAsync(db, 1000m, requestedBonuses: 0m, null,
            new[] { new SaleItemDto(10, 1m, 300m, 5), new SaleItemDto(20, 1m, 700m, 2) });

        Assert.Equal(21m, result.EarnedBonuses);
        Assert.Equal(1000m, result.FinalAmount);
    }

    [Fact]
    public async Task Calculate_should_cap_total_discount_and_leave_minimum_payment()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, bonusBalance: 0m);
        SeedOffer(db, new Offer
        {
            Id = 4,
            StatusType = "Active",
            Name = "Слишком большая скидка",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(1),
            DiscountType = "Fixed",
            DiscountValue = 2000m,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = "AllReceipt",
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var result = await CalculateAsync(db, 300m, requestedBonuses: 50m, null,
            new[] { new SaleItemDto(1, 1m, 300m, 1) });

        Assert.Equal(299m, result.DiscountAmount);
        Assert.Equal(0m, result.SpentBonuses);
        Assert.Equal(1m, result.FinalAmount);
        Assert.Contains(result.Warnings ?? Array.Empty<string>(), x => x.Contains("минимум 1 рубль", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Calculate_should_ignore_archived_expired_deleted_and_min_amount_offers()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, bonusBalance: 0m);
        SeedOffer(db, new Offer
        {
            Id = 5,
            StatusType = "Active",
            Name = "Рабочая",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(1),
            DiscountType = "Fixed",
            DiscountValue = 10m,
            BonusAccrualType = "Fixed",
            BonusValue = 1m,
            Applicability = "AllReceipt",
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow
        });
        SeedOffer(db, new Offer { Id = 6, StatusType = "Archived", Name = "Архивная", StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(1), DiscountType = "Fixed", DiscountValue = 100m, BonusAccrualType = "Fixed", BonusValue = 100m, Applicability = "AllReceipt", CreatedAt = DateTime.UtcNow });
        SeedOffer(db, new Offer { Id = 7, StatusType = "Active", Name = "Истекла", StartDate = DateTime.UtcNow.AddDays(-10), EndDate = DateTime.UtcNow.AddDays(-1), DiscountType = "Fixed", DiscountValue = 100m, BonusAccrualType = "Fixed", BonusValue = 100m, Applicability = "AllReceipt", CreatedAt = DateTime.UtcNow });
        SeedOffer(db, new Offer { Id = 8, StatusType = "Active", Name = "Удалена", IsDeleted = true, StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(1), DiscountType = "Fixed", DiscountValue = 100m, BonusAccrualType = "Fixed", BonusValue = 100m, Applicability = "AllReceipt", CreatedAt = DateTime.UtcNow });
        SeedOffer(db, new Offer { Id = 9, StatusType = "Active", Name = "Минимум", StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(1), DiscountType = "Fixed", DiscountValue = 100m, BonusAccrualType = "Fixed", BonusValue = 100m, Applicability = "AllReceipt", MinReceiptAmount = 1000m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var result = await CalculateAsync(db, 500m, requestedBonuses: 0m, null,
            new[] { new SaleItemDto(1, 1m, 500m, 1) });

        Assert.Equal(10m, result.DiscountAmount);
        Assert.Equal(1m, result.EarnedBonuses);
        Assert.Equal(new[] { 5 }, result.AppliedOfferIds);
    }

    [Fact]
    public async Task Confirm_should_write_redeem_and_accrual_ledger_operations_with_balances()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", BonusBalance = 100m, CreatedAt = DateTime.UtcNow });
        db.Purchases.Add(new Purchase { Id = 77, CustomerId = 1, CashierId = 10, SpentBonuses = 25m, EarnedBonuses = 7m, CreatedAt = DateTime.UtcNow });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 77, Status = "Calculated", CorrelationId = "corr", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var publisher = new FakeLoyaltyPublisher();
        var service = new LoyaltyWorkflowService(db, publisher, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        await service.HandleConfirmAsync("corr-confirm", new ConfirmReceiptCommand(77, "WS-01"), CancellationToken.None);

        var operations = await db.BonusOperations.OrderBy(x => x.CreatedAt).ToListAsync();
        Assert.Equal(2, operations.Count);
        Assert.Equal("Redeem", operations[0].OperationType);
        Assert.Equal(-25m, operations[0].Amount);
        Assert.Equal(100m, operations[0].BalanceBefore);
        Assert.Equal(75m, operations[0].BalanceAfter);
        Assert.Equal("Accrual", operations[1].OperationType);
        Assert.Equal(7m, operations[1].Amount);
        Assert.Equal(75m, operations[1].BalanceBefore);
        Assert.Equal(82m, operations[1].BalanceAfter);
        Assert.Equal(82m, db.Customers.Single().BonusBalance);
    }

    [Fact]
    public async Task Rollback_after_confirm_should_write_compensation_ledger_operations_and_keep_used_coupon_archived()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", BonusBalance = 100m, CreatedAt = DateTime.UtcNow });
        db.Offers.Add(new Offer
        {
            Id = 88,
            OwnerCustomerId = 1,
            StatusType = "Active",
            Code = "LEDGER100",
            Name = "Купон менеджера",
            Description = "Купон, применённый при расчёте",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(10),
            DiscountType = "Fixed",
            DiscountValue = 100m,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = "AllReceipt",
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow
        });
        db.Purchases.Add(new Purchase { Id = 88, CustomerId = 1, CashierId = 10, SpentBonuses = 20m, EarnedBonuses = 10m, CouponId = 88, CreatedAt = DateTime.UtcNow });
        db.OfferPurchases.Add(new OfferPurchase { OfferId = 88, PurchaseId = 88 });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 88, Status = "Calculated", CorrelationId = "corr", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new LoyaltyWorkflowService(db, new FakeLoyaltyPublisher(), new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        await service.HandleConfirmAsync("corr-confirm", new ConfirmReceiptCommand(88, "WS-01"), CancellationToken.None);
        Assert.Equal(88, db.Purchases.Single().CouponId);

        await service.HandleRollbackAsync("corr-rollback", new RollbackReceiptCommand(88, "WS-01", "Отмена оплаты"), CancellationToken.None);

        var operations = await db.BonusOperations.OrderBy(x => x.CreatedAt).ToListAsync();
        Assert.Contains(operations, x => x.OperationType == "RedeemRollback" && x.Amount == 20m);
        Assert.Contains(operations, x => x.OperationType == "AccrualRollback" && x.Amount == -10m);
        Assert.Equal(100m, db.Customers.Single().BonusBalance);
        Assert.Null(db.Purchases.Single().CouponId);
        Assert.False(db.Offers.Single(x => x.Id == 88).IsDeleted);
        Assert.Equal("Archived", db.Offers.Single(x => x.Id == 88).StatusType);
        Assert.Equal("RolledBack", db.PurchaseProcessingStates.Single().Status);
    }

    [Fact]
    public async Task Confirm_should_publish_failure_and_not_commit_when_customer_balance_became_insufficient()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", BonusBalance = 5m, CreatedAt = DateTime.UtcNow });
        db.Purchases.Add(new Purchase { Id = 99, CustomerId = 1, CashierId = 10, SpentBonuses = 20m, EarnedBonuses = 0m, CreatedAt = DateTime.UtcNow });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 99, Status = "Calculated", CorrelationId = "corr", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var publisher = new FakeLoyaltyPublisher();
        var service = new LoyaltyWorkflowService(db, publisher, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        await service.HandleConfirmAsync("corr-confirm", new ConfirmReceiptCommand(99, "WS-01"), CancellationToken.None);

        var failure = JsonSerializer.Deserialize<LoyaltyFailedEvent>(publisher.Messages.Single().PayloadJson)!;
        Assert.Equal("not_enough_bonuses", failure.ErrorCode);
        Assert.Equal(5m, db.Customers.Single().BonusBalance);
        Assert.Empty(db.BonusOperations);
        Assert.Equal("Calculated", db.PurchaseProcessingStates.Single().Status);
    }

    private static void SeedCustomer(LoyaltyServer.Infrastructure.Persistence.LoyaltyDbContext db, decimal bonusBalance)
    {
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", BonusBalance = bonusBalance, CreatedAt = DateTime.UtcNow });
    }

    private static void SeedOffer(LoyaltyServer.Infrastructure.Persistence.LoyaltyDbContext db, Offer offer) => db.Offers.Add(offer);

    private static async Task<CalculateReceiptResult> CalculateAsync(
        LoyaltyServer.Infrastructure.Persistence.LoyaltyDbContext db,
        decimal initialAmount,
        decimal requestedBonuses,
        string? couponCode,
        IReadOnlyCollection<SaleItemDto> items)
    {
        var publisher = new FakeLoyaltyPublisher();
        var service = new LoyaltyWorkflowService(db, publisher, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        await service.HandleCalculateAsync("corr", new CalculateLoyaltyCommand(
            123,
            1,
            "POS-01",
            "+79990001122",
            initialAmount,
            couponCode,
            requestedBonuses,
            "WS-01",
            items), CancellationToken.None);

        return JsonSerializer.Deserialize<CalculateReceiptResult>(publisher.Messages.Single().PayloadJson)!;
    }
}
