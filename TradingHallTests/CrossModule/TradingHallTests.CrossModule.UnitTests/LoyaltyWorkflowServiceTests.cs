using System.Text.Json;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;
using LoyaltyServer.Infrastructure.Concurrency;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class LoyaltyWorkflowServiceTests
{
    [Fact]
    public async Task Calculate_should_apply_discounts_and_requested_bonuses()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var customer = new Customer
        {
            Id = 1,
            Phone = "+79990001122",
            Name = "Иван Иванов",
            BonusBalance = 200m,
            CreatedAt = DateTime.UtcNow
        };
        db.Customers.Add(customer);
        db.Offers.AddRange(
            new Offer
            {
                Id = 1,
                StatusType = "Active",
                Name = "Чек 10%",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(1),
                DiscountType = "Percent",
                DiscountValue = 10m,
                BonusAccrualType = "Fixed",
                BonusValue = 20m,
                Applicability = "AllReceipt",
                MinReceiptAmount = 500m,
                CreatedAt = DateTime.UtcNow
            },
            new Offer
            {
                Id = 2,
                StatusType = "Active",
                OwnerCustomerId = 1,
                Name = "Категория 5%",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(1),
                DiscountType = "Percent",
                DiscountValue = 5m,
                BonusAccrualType = "Fixed",
                BonusValue = 5m,
                Applicability = "Category",
                TargetCategoryId = 2,
                MinReceiptAmount = 100m,
                CreatedAt = DateTime.UtcNow
            });
        await db.SaveChangesAsync();

        var publisher = new FakeLoyaltyPublisher();
        var sms = new FakeLoyaltySmsService();
        var service = new LoyaltyWorkflowService(db, publisher, sms, new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        await service.HandleCalculateAsync(
            "corr-1",
            new CalculateLoyaltyCommand(
                100,
                1,
                "POS-01",
                "+79990001122",
                1000m,
                null,
                50m,
                "WS-TEST-01",
                new[]
                {
                    new SaleItemDto(1, 1, 400m, 1),
                    new SaleItemDto(2, 1, 600m, 2)
                }),
            CancellationToken.None);

        var msg = publisher.Messages.Single();
        var result = JsonSerializer.Deserialize<CalculateReceiptResult>(msg.PayloadJson)!;

        Assert.Equal(820m, result.FinalAmount);
        Assert.Equal(130m, result.DiscountAmount);
        Assert.Equal(50m, result.SpentBonuses);
        Assert.Equal(25m, result.EarnedBonuses);
    }

    [Fact]
    public async Task Calculate_should_publish_failure_when_customer_not_found()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var publisher = new FakeLoyaltyPublisher();
        var service = new LoyaltyWorkflowService(db, publisher, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        await service.HandleCalculateAsync("corr", new CalculateLoyaltyCommand(
            100,
            1,
            "POS-01",
            "+70000000000",
            500m,
            null,
            0m,
            "WS-01",
            new[] { new SaleItemDto(1, 1, 500m, 1) }), CancellationToken.None);

        var msg = publisher.Messages.Single();
        var failure = JsonSerializer.Deserialize<LoyaltyFailedEvent>(msg.PayloadJson)!;
        Assert.Equal("LoyaltyFailedEvent", msg.MessageType);
        Assert.Equal("customer_not_found", failure.ErrorCode);
    }

    [Fact]
    public async Task Calculate_should_limit_requested_bonuses_by_customer_balance_and_receipt_amount()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001123", Name = "Иван", BonusBalance = 30m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var publisher = new FakeLoyaltyPublisher();
        var service = new LoyaltyWorkflowService(db, publisher, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        await service.HandleCalculateAsync("corr", new CalculateLoyaltyCommand(
            101, 1, "POS-01", "+79990001123", 20m, null, 50m, "WS-01",
            new[] { new SaleItemDto(1, 1, 20m, 1) }), CancellationToken.None);

        var result = JsonSerializer.Deserialize<CalculateReceiptResult>(publisher.Messages.Single().PayloadJson)!;
        Assert.Equal(19m, result.SpentBonuses);
        Assert.Equal(1m, result.FinalAmount);
        Assert.Contains(result.Warnings ?? Array.Empty<string>(), x => x.Contains("минимум 1 рубль", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Calculate_should_apply_default_offers_and_one_coupon_when_coupon_code_is_provided()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001124", Name = "Иван", BonusBalance = 0m, CreatedAt = DateTime.UtcNow });
        db.Offers.AddRange(
            new Offer
            {
                Id = 1,
                StatusType = "Active",
                Name = "Общая 10%",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(1),
                DiscountType = "Percent",
                DiscountValue = 10m,
                BonusAccrualType = "Fixed",
                BonusValue = 0m,
                Applicability = "AllReceipt",
                MinReceiptAmount = 0m,
                CreatedAt = DateTime.UtcNow
            },
            new Offer
            {
                Id = 2,
                StatusType = "Active",
                Code = "COUPON100",
                OwnerCustomerId = 1,
                Name = "Купон 100",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(1),
                DiscountType = "Fixed",
                DiscountValue = 100m,
                BonusAccrualType = "Fixed",
                BonusValue = 0m,
                Applicability = "AllReceipt",
                MinReceiptAmount = 0m,
                CreatedAt = DateTime.UtcNow
            });
        await db.SaveChangesAsync();

        var publisher = new FakeLoyaltyPublisher();
        var service = new LoyaltyWorkflowService(db, publisher, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        await service.HandleCalculateAsync("corr", new CalculateLoyaltyCommand(
            102, 1, "POS-01", "+79990001124", 1000m, "COUPON100", 0m, "WS-01",
            new[] { new SaleItemDto(1, 1, 1000m, 1) }), CancellationToken.None);

        var result = JsonSerializer.Deserialize<CalculateReceiptResult>(publisher.Messages.Single().PayloadJson)!;
        Assert.Equal(800m, result.FinalAmount);
        Assert.Equal(200m, result.DiscountAmount);
        Assert.Equal(new[] { 1, 2 }, result.AppliedOfferIds.OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task Confirm_should_print_existing_customer_coupons_without_generating_new_coupon()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001125", Name = "Иван", BonusBalance = 100m, CreatedAt = DateTime.UtcNow });
        db.Offers.Add(new Offer
        {
            Id = 7,
            StatusType = "Active",
            Code = "USER50",
            OwnerCustomerId = 1,
            Name = "Купон пользователя",
            Description = "50 рублей",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(10),
            DiscountType = "Fixed",
            DiscountValue = 50m,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = "AllReceipt",
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow
        });
        db.Purchases.Add(new Purchase { Id = 5, CustomerId = 1, CashierId = 1, SpentBonuses = 20m, EarnedBonuses = 10m, CreatedAt = DateTime.UtcNow });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 5, Status = "Calculated", CorrelationId = "corr", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var publisher = new FakeLoyaltyPublisher();
        var sms = new FakeLoyaltySmsService();
        var service = new LoyaltyWorkflowService(db, publisher, sms, new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        await service.HandleConfirmAsync("corr-confirm", new ConfirmReceiptCommand(5, "WS-01"), CancellationToken.None);

        var result = JsonSerializer.Deserialize<WorkflowResult>(publisher.Messages.Single().PayloadJson)!;
        Assert.Equal(90m, db.Customers.Single().BonusBalance);
        Assert.Equal("Confirmed", result.Status);
        Assert.NotNull(result.CouponPrint);
        Assert.Equal("USER50", result.CouponPrint!.CouponCode);
        Assert.Single(result.CouponsToPrint);
        Assert.Empty(sms.SentTexts);
    }

    [Fact]
    public async Task Confirm_should_be_idempotent_when_purchase_already_confirmed()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001126", Name = "Иван", BonusBalance = 100m, CreatedAt = DateTime.UtcNow });
        db.Purchases.Add(new Purchase { Id = 6, CustomerId = 1, CashierId = 1, SpentBonuses = 20m, EarnedBonuses = 10m, CreatedAt = DateTime.UtcNow });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 6, Status = "Confirmed", CorrelationId = "corr", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var publisher = new FakeLoyaltyPublisher();
        var service = new LoyaltyWorkflowService(db, publisher, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        await service.HandleConfirmAsync("corr-confirm", new ConfirmReceiptCommand(6, "WS-01"), CancellationToken.None);
        var result = JsonSerializer.Deserialize<WorkflowResult>(publisher.Messages.Single().PayloadJson)!;

        Assert.Equal("Confirmed", result.Status);
        Assert.Contains("уже была подтверждена", result.Message);
        Assert.Equal(100m, db.Customers.Single().BonusBalance);
    }

    [Fact]
    public async Task Confirm_and_rollback_should_compensate_balance()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer
        {
            Id = 1,
            Phone = "+79990001122",
            Name = "Иван Иванов",
            BonusBalance = 100m,
            CreatedAt = DateTime.UtcNow
        });
        db.Purchases.Add(new Purchase
        {
            Id = 5,
            CustomerId = 1,
            CashierId = 1,
            SpentBonuses = 20m,
            EarnedBonuses = 10m,
            CreatedAt = DateTime.UtcNow
        });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState
        {
            PurchaseId = 5,
            Status = "Calculated",
            CorrelationId = "corr",
            WorkstationCode = "WS-TEST-01",
            UpdatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var publisher = new FakeLoyaltyPublisher();
        var sms = new FakeLoyaltySmsService();
        var service = new LoyaltyWorkflowService(db, publisher, sms, new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        await service.HandleConfirmAsync("corr-confirm", new ConfirmReceiptCommand(5, "WS-TEST-01"), CancellationToken.None);
        Assert.Equal(90m, db.Customers.Single().BonusBalance);

        await service.HandleRollbackAsync("corr-rollback", new RollbackReceiptCommand(5, "WS-TEST-01", "Возврат"), CancellationToken.None);
        Assert.Equal(100m, db.Customers.Single().BonusBalance);
    }

    [Fact]
    public async Task Rollback_should_unlink_applied_coupon_but_keep_used_coupon_archived()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001127", Name = "Иван", BonusBalance = 100m, CreatedAt = DateTime.UtcNow });
        db.Offers.Add(new Offer
        {
            Id = 77,
            OwnerCustomerId = 1,
            StatusType = "Active",
            Code = "ROLL100",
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
        db.Purchases.Add(new Purchase { Id = 7, CustomerId = 1, CashierId = 1, SpentBonuses = 20m, EarnedBonuses = 10m, CouponId = 77, CreatedAt = DateTime.UtcNow });
        db.OfferPurchases.Add(new OfferPurchase { OfferId = 77, PurchaseId = 7 });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 7, Status = "Calculated", CorrelationId = "corr", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var publisher = new FakeLoyaltyPublisher();
        var service = new LoyaltyWorkflowService(db, publisher, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        await service.HandleConfirmAsync("corr-confirm", new ConfirmReceiptCommand(7, "WS-01"), CancellationToken.None);
        Assert.Equal(77, db.Purchases.Single(x => x.Id == 7).CouponId);

        publisher.Messages.Clear();
        await service.HandleRollbackAsync("corr-rollback", new RollbackReceiptCommand(7, "WS-01", "Отмена"), CancellationToken.None);

        var coupon = db.Offers.Single(x => x.Id == 77);
        Assert.False(coupon.IsDeleted);
        Assert.Equal("Archived", coupon.StatusType);
        Assert.Null(db.Purchases.Single(x => x.Id == 7).CouponId);
        Assert.Empty(db.OfferPurchases.Where(x => x.PurchaseId == 7));
        Assert.Equal(100m, db.Customers.Single().BonusBalance);
    }
}
