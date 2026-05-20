using System.Text.Json;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Concurrency;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class LoyaltyWorkflowAdditionalEdgeTests
{
    [Fact]
    public async Task Calculate_should_publish_validation_failure_for_invalid_receipt_sum()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", BonusBalance = 100m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeLoyaltyPublisher();
        var service = CreateService(db, publisher);

        await service.HandleCalculateAsync("corr-invalid", new CalculateLoyaltyCommand(
            1,
            1,
            "POS-01",
            "+79990001122",
            500m,
            null,
            0m,
            "WS-01",
            new[] { new SaleItemDto(1, 1m, 499m, 10) }), CancellationToken.None);

        var failure = JsonSerializer.Deserialize<LoyaltyFailedEvent>(publisher.Messages.Single().PayloadJson)!;
        Assert.Equal("validation_failed", failure.ErrorCode);
        Assert.Empty(db.Purchases);
        Assert.Empty(db.PurchaseProcessingStates);
    }

    [Fact]
    public async Task Calculate_should_archive_expired_offers_and_ignore_their_discount()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001123", Name = "Иван", BonusBalance = 0m, CreatedAt = DateTime.UtcNow });
        db.Offers.AddRange(
            ActiveOffer(1, "Действующая", discountValue: 10m),
            new Offer
            {
                Id = 2,
                StatusType = "Active",
                Name = "Просроченная",
                StartDate = DateTime.UtcNow.AddDays(-30),
                EndDate = DateTime.UtcNow.AddDays(-1),
                DiscountType = "Percent",
                DiscountValue = 90m,
                BonusAccrualType = "Fixed",
                BonusValue = 99m,
                Applicability = "AllReceipt",
                MinReceiptAmount = 0m,
                CreatedAt = DateTime.UtcNow.AddDays(-30)
            });
        await db.SaveChangesAsync();
        var publisher = new FakeLoyaltyPublisher();
        var service = CreateService(db, publisher);

        await service.HandleCalculateAsync("corr-expired", NewCalculateCommand(10, "+79990001123", 1000m), CancellationToken.None);

        var result = JsonSerializer.Deserialize<CalculateReceiptResult>(publisher.Messages.Single().PayloadJson)!;
        Assert.Equal(900m, result.FinalAmount);
        Assert.Equal(new[] { 1 }, result.AppliedOfferIds.ToArray());
        Assert.Equal("Archived", db.Offers.Single(x => x.Id == 2).StatusType);
        Assert.Contains(db.AuditLogs, x => x.Action == "ExpiredArchived" && x.EntityId == "2");
    }

    [Fact]
    public async Task Calculate_should_apply_product_and_category_offers_only_to_matching_positions()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001124", Name = "Иван", BonusBalance = 0m, CreatedAt = DateTime.UtcNow });
        db.Offers.AddRange(
            new Offer
            {
                Id = 1,
                StatusType = "Active",
                Name = "Товар 10%",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(10),
                DiscountType = "Percent",
                DiscountValue = 10m,
                BonusAccrualType = "Fixed",
                BonusValue = 0m,
                Applicability = "Product",
                TargetProductId = 100,
                MinReceiptAmount = 0m,
                CreatedAt = DateTime.UtcNow
            },
            new Offer
            {
                Id = 2,
                StatusType = "Active",
                Name = "Категория 5%",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(10),
                DiscountType = "Percent",
                DiscountValue = 5m,
                BonusAccrualType = "Percent",
                BonusValue = 1m,
                Applicability = "Category",
                TargetCategoryId = 20,
                MinReceiptAmount = 0m,
                CreatedAt = DateTime.UtcNow
            });
        await db.SaveChangesAsync();
        var publisher = new FakeLoyaltyPublisher();
        var service = CreateService(db, publisher);

        await service.HandleCalculateAsync("corr-targets", new CalculateLoyaltyCommand(
            11,
            1,
            "POS-01",
            "+79990001124",
            1000m,
            null,
            0m,
            "WS-01",
            new[]
            {
                new SaleItemDto(100, 2m, 100m, 10),
                new SaleItemDto(200, 4m, 100m, 20),
                new SaleItemDto(300, 4m, 100m, 30)
            }), CancellationToken.None);

        var result = JsonSerializer.Deserialize<CalculateReceiptResult>(publisher.Messages.Single().PayloadJson)!;
        Assert.Equal(960m, result.FinalAmount);
        Assert.Equal(40m, result.DiscountAmount);
        Assert.Equal(4m, result.EarnedBonuses);
        Assert.Equal(new[] { 1, 2 }, result.AppliedOfferIds.OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task Calculate_should_fail_when_coupon_belongs_to_another_customer()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.AddRange(
            new Customer { Id = 1, Phone = "+79990001125", Name = "Иван", CreatedAt = DateTime.UtcNow },
            new Customer { Id = 2, Phone = "+79990001126", Name = "Анна", CreatedAt = DateTime.UtcNow });
        db.Offers.Add(ActiveCoupon(10, ownerCustomerId: 2, code: "OWNERONLY", discountValue: 100m));
        await db.SaveChangesAsync();
        var publisher = new FakeLoyaltyPublisher();
        var service = CreateService(db, publisher);

        await service.HandleCalculateAsync("corr-coupon-owner", NewCalculateCommand(12, "+79990001125", 500m, couponCode: "OWNERONLY"), CancellationToken.None);

        var failure = JsonSerializer.Deserialize<LoyaltyFailedEvent>(publisher.Messages.Single().PayloadJson)!;
        Assert.Equal("coupon_not_applicable", failure.ErrorCode);
        Assert.Contains("другим покупателем", failure.ErrorMessage);
        Assert.Empty(db.Purchases);
    }

    [Fact]
    public async Task Calculate_should_use_coupon_code_case_insensitively_and_replace_existing_links_on_recalculation()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001127", Name = "Иван", BonusBalance = 0m, CreatedAt = DateTime.UtcNow });
        db.Offers.AddRange(ActiveOffer(1, "Общая 10%", discountValue: 10m), ActiveCoupon(2, 1, "MiX100", 100m));
        db.Purchases.Add(new Purchase { Id = 13, CustomerId = 1, CashierId = 1, SpentBonuses = 0m, EarnedBonuses = 0m, CreatedAt = DateTime.UtcNow, IsDeleted = true });
        db.OfferPurchases.Add(new OfferPurchase { PurchaseId = 13, OfferId = 1 });
        await db.SaveChangesAsync();
        var publisher = new FakeLoyaltyPublisher();
        var service = CreateService(db, publisher);

        await service.HandleCalculateAsync("corr-recalc", NewCalculateCommand(13, "+79990001127", 1000m, couponCode: " mix100 "), CancellationToken.None);

        var purchase = db.Purchases.Single(x => x.Id == 13);
        Assert.False(purchase.IsDeleted);
        Assert.Equal(2, purchase.CouponId);
        Assert.Equal(new[] { 1, 2 }, db.OfferPurchases.Where(x => x.PurchaseId == 13).Select(x => x.OfferId).OrderBy(x => x).ToArray());
        var result = JsonSerializer.Deserialize<CalculateReceiptResult>(publisher.Messages.Single().PayloadJson)!;
        Assert.Equal(800m, result.FinalAmount);
    }

    [Fact]
    public async Task Confirm_should_publish_failure_when_customer_balance_is_lower_than_planned_redeem()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001128", Name = "Иван", BonusBalance = 10m, CreatedAt = DateTime.UtcNow });
        db.Purchases.Add(new Purchase { Id = 14, CustomerId = 1, CashierId = 1, SpentBonuses = 50m, EarnedBonuses = 5m, CreatedAt = DateTime.UtcNow });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 14, Status = "Calculated", CorrelationId = "calc", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeLoyaltyPublisher();
        var service = CreateService(db, publisher);

        await service.HandleConfirmAsync("corr-confirm-fail", new ConfirmReceiptCommand(14, "WS-01"), CancellationToken.None);

        var failure = JsonSerializer.Deserialize<LoyaltyFailedEvent>(publisher.Messages.Single().PayloadJson)!;
        Assert.Equal("not_enough_bonuses", failure.ErrorCode);
        Assert.Equal(10m, db.Customers.Single().BonusBalance);
        Assert.Empty(db.BonusOperations);
        Assert.Equal("Calculated", db.PurchaseProcessingStates.Single().Status);
    }

    [Fact]
    public async Task Confirm_should_create_redeem_and_accrual_ledger_rows_and_archive_used_coupon()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001129", Name = "Иван", BonusBalance = 200m, CreatedAt = DateTime.UtcNow });
        db.Offers.Add(ActiveCoupon(5, 1, "USED100", 100m));
        db.Purchases.Add(new Purchase { Id = 15, CustomerId = 1, CashierId = 7, SpentBonuses = 50m, EarnedBonuses = 25m, CouponId = 5, CreatedAt = DateTime.UtcNow });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 15, Status = "Calculated", CorrelationId = "calc", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeLoyaltyPublisher();
        var service = CreateService(db, publisher);

        await service.HandleConfirmAsync("corr-confirm", new ConfirmReceiptCommand(15, "WS-01"), CancellationToken.None);

        Assert.Equal(175m, db.Customers.Single().BonusBalance);
        Assert.Equal("Archived", db.Offers.Single(x => x.Id == 5).StatusType);
        Assert.Equal("Confirmed", db.PurchaseProcessingStates.Single().Status);
        var operations = db.BonusOperations.ToDictionary(x => x.OperationType);
        Assert.Equal(-50m, operations["Redeem"].Amount);
        Assert.Equal(200m, operations["Redeem"].BalanceBefore);
        Assert.Equal(150m, operations["Redeem"].BalanceAfter);
        Assert.Equal(25m, operations["Accrual"].Amount);
        Assert.Equal(150m, operations["Accrual"].BalanceBefore);
        Assert.Equal(175m, operations["Accrual"].BalanceAfter);
        Assert.Contains(db.AuditLogs, x => x.Action == "CouponUsedArchived");
        Assert.Equal("ReceiptConfirmedEvent", publisher.Messages.Single().MessageType);
    }

    [Fact]
    public async Task Confirm_should_fail_when_purchase_was_already_rolled_back()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001130", Name = "Иван", BonusBalance = 100m, CreatedAt = DateTime.UtcNow });
        db.Purchases.Add(new Purchase { Id = 16, CustomerId = 1, CashierId = 1, SpentBonuses = 10m, EarnedBonuses = 5m, CreatedAt = DateTime.UtcNow, IsDeleted = true });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 16, Status = "RolledBack", CorrelationId = "rollback", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeLoyaltyPublisher();
        var service = CreateService(db, publisher);

        await service.HandleConfirmAsync("corr-after-rollback", new ConfirmReceiptCommand(16, "WS-01"), CancellationToken.None);

        var failure = JsonSerializer.Deserialize<LoyaltyFailedEvent>(publisher.Messages.Single().PayloadJson)!;
        Assert.Equal("purchase_rolled_back", failure.ErrorCode);
        Assert.Equal(100m, db.Customers.Single().BonusBalance);
    }

    [Fact]
    public async Task Rollback_confirmed_purchase_should_reverse_ledger_and_remove_offer_links()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001131", Name = "Иван", BonusBalance = 175m, CreatedAt = DateTime.UtcNow });
        var archivedCoupon = ActiveCoupon(9, 1, "ARCHIVED", 100m);
        archivedCoupon.StatusType = "Archived";
        db.Offers.Add(archivedCoupon);
        db.Purchases.Add(new Purchase { Id = 17, CustomerId = 1, CashierId = 3, SpentBonuses = 50m, EarnedBonuses = 25m, CouponId = 9, CreatedAt = DateTime.UtcNow });
        db.OfferPurchases.Add(new OfferPurchase { OfferId = 9, PurchaseId = 17 });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 17, Status = "Confirmed", CorrelationId = "confirm", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeLoyaltyPublisher();
        var service = CreateService(db, publisher);

        await service.HandleRollbackAsync("corr-rollback", new RollbackReceiptCommand(17, "WS-01", "Возврат товара"), CancellationToken.None);

        Assert.Equal(200m, db.Customers.Single().BonusBalance);
        var purchase = db.Purchases.Single();
        Assert.True(purchase.IsDeleted);
        Assert.Null(purchase.CouponId);
        Assert.Empty(db.OfferPurchases);
        Assert.Equal("Archived", db.Offers.Single().StatusType);
        var rollbackOperations = db.BonusOperations.ToDictionary(x => x.OperationType);
        Assert.Equal(50m, rollbackOperations["RedeemRollback"].Amount);
        Assert.Equal(175m, rollbackOperations["RedeemRollback"].BalanceBefore);
        Assert.Equal(225m, rollbackOperations["RedeemRollback"].BalanceAfter);
        Assert.Equal(-25m, rollbackOperations["AccrualRollback"].Amount);
        Assert.Equal(225m, rollbackOperations["AccrualRollback"].BalanceBefore);
        Assert.Equal(200m, rollbackOperations["AccrualRollback"].BalanceAfter);
        Assert.Equal("ReceiptRolledBackEvent", publisher.Messages.Single().MessageType);
    }

    [Fact]
    public async Task Rollback_calculated_purchase_should_not_create_bonus_operations()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001132", Name = "Иван", BonusBalance = 100m, CreatedAt = DateTime.UtcNow });
        db.Purchases.Add(new Purchase { Id = 18, CustomerId = 1, CashierId = 1, SpentBonuses = 30m, EarnedBonuses = 20m, CreatedAt = DateTime.UtcNow });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 18, Status = "Calculated", CorrelationId = "calc", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeLoyaltyPublisher();
        var service = CreateService(db, publisher);

        await service.HandleRollbackAsync("corr-rollback-calc", new RollbackReceiptCommand(18, "WS-01", "Отказ до оплаты"), CancellationToken.None);

        Assert.Equal(100m, db.Customers.Single().BonusBalance);
        Assert.Empty(db.BonusOperations);
        Assert.True(db.Purchases.Single().IsDeleted);
        Assert.Equal("RolledBack", db.PurchaseProcessingStates.Single().Status);
    }

    [Fact]
    public async Task Rollback_should_be_idempotent_for_already_rolled_back_purchase()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001133", Name = "Иван", BonusBalance = 100m, CreatedAt = DateTime.UtcNow });
        db.Purchases.Add(new Purchase { Id = 19, CustomerId = 1, CashierId = 1, SpentBonuses = 30m, EarnedBonuses = 20m, CreatedAt = DateTime.UtcNow, IsDeleted = true });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 19, Status = "RolledBack", CorrelationId = "rollback", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeLoyaltyPublisher();
        var service = CreateService(db, publisher);

        await service.HandleRollbackAsync("corr-rollback-again", new RollbackReceiptCommand(19, "WS-01", "Повтор"), CancellationToken.None);

        var result = JsonSerializer.Deserialize<WorkflowResult>(publisher.Messages.Single().PayloadJson)!;
        Assert.Equal("RolledBack", result.Status);
        Assert.Contains("уже была отменена", result.Message);
        Assert.Empty(db.BonusOperations);
        Assert.Equal(100m, db.Customers.Single().BonusBalance);
    }

    [Fact]
    public async Task Confirm_should_fail_when_coupon_expired_between_calculation_and_confirmation()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001134", Name = "Иван", BonusBalance = 100m, CreatedAt = DateTime.UtcNow });
        db.Offers.Add(new Offer
        {
            Id = 77,
            StatusType = "Active",
            Code = "OLD",
            OwnerCustomerId = 1,
            Name = "Просрочился",
            StartDate = DateTime.UtcNow.AddDays(-10),
            EndDate = DateTime.UtcNow.AddMilliseconds(-1),
            DiscountType = "Fixed",
            DiscountValue = 10m,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = "AllReceipt",
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow.AddDays(-10)
        });
        db.Purchases.Add(new Purchase { Id = 20, CustomerId = 1, CashierId = 1, SpentBonuses = 0m, EarnedBonuses = 0m, CouponId = 77, CreatedAt = DateTime.UtcNow });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 20, Status = "Calculated", CorrelationId = "calc", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeLoyaltyPublisher();
        var service = CreateService(db, publisher);

        await service.HandleConfirmAsync("corr-expired-coupon", new ConfirmReceiptCommand(20, "WS-01"), CancellationToken.None);

        var failure = JsonSerializer.Deserialize<LoyaltyFailedEvent>(publisher.Messages.Single().PayloadJson)!;
        Assert.Equal("coupon_not_available", failure.ErrorCode);
        Assert.Equal("Archived", db.Offers.Single().StatusType);
        Assert.Empty(db.BonusOperations);
    }

    private static LoyaltyWorkflowService CreateService(LoyaltyServer.Infrastructure.Persistence.LoyaltyDbContext db, FakeLoyaltyPublisher publisher)
        => new(db, publisher, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

    private static CalculateLoyaltyCommand NewCalculateCommand(int receiptId, string phone, decimal amount, string? couponCode = null)
        => new(
            receiptId,
            1,
            "POS-01",
            phone,
            amount,
            couponCode,
            0m,
            "WS-01",
            new[] { new SaleItemDto(1, 1m, amount, 10) });

    private static Offer ActiveOffer(int id, string name, decimal discountValue)
        => new()
        {
            Id = id,
            StatusType = "Active",
            Name = name,
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(10),
            DiscountType = "Percent",
            DiscountValue = discountValue,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = "AllReceipt",
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow
        };

    private static Offer ActiveCoupon(int id, int ownerCustomerId, string code, decimal discountValue)
        => new()
        {
            Id = id,
            StatusType = "Active",
            Code = code,
            OwnerCustomerId = ownerCustomerId,
            Name = $"Купон {code}",
            Description = "Персональный купон",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(10),
            DiscountType = "Fixed",
            DiscountValue = discountValue,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = "AllReceipt",
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow
        };
}
