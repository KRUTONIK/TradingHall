using System.Text.Json;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Concurrency;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class LoyaltyValidationAndCalculationTests
{
    [Fact]
    public async Task Calculate_should_cap_percent_discount_to_keep_one_ruble_for_payment()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, 1, "+79990003001", bonusBalance: 0m);
        db.Offers.Add(Offer(1, "Почти полный процент", "Percent", 99.99m, ownerId: null, code: null));
        await db.SaveChangesAsync();

        var result = await CalculateAsync(db, "+79990003001", 100m, requestedBonuses: 0m, couponCode: null);

        Assert.Equal(99m, result.DiscountAmount);
        Assert.Equal(1m, result.FinalAmount);
        Assert.Contains(result.Warnings ?? Array.Empty<string>(), x => x.Contains("минимум 1 рубль", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Calculate_should_cap_requested_bonuses_after_discount_to_keep_one_ruble()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, 1, "+79990003002", bonusBalance: 500m);
        db.Offers.Add(Offer(1, "Скидка 50", "Fixed", 50m, ownerId: null, code: null, minReceiptAmount: 51m));
        await db.SaveChangesAsync();

        var result = await CalculateAsync(db, "+79990003002", 100m, requestedBonuses: 100m, couponCode: null);

        Assert.Equal(50m, result.DiscountAmount);
        Assert.Equal(49m, result.SpentBonuses);
        Assert.Equal(1m, result.FinalAmount);
        Assert.Contains(result.Warnings ?? Array.Empty<string>(), x => x.Contains("Списание бонусов ограничено", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Calculate_should_report_when_requested_bonuses_exceed_customer_balance()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, 1, "+79990003003", bonusBalance: 25m);
        await db.SaveChangesAsync();

        var result = await CalculateAsync(db, "+79990003003", 100m, requestedBonuses: 50m, couponCode: null);

        Assert.Equal(25m, result.SpentBonuses);
        Assert.Equal(75m, result.FinalAmount);
        Assert.Contains(result.Warnings ?? Array.Empty<string>(), x => x.Contains("на счёте доступно 25", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Calculate_should_cap_requested_bonuses_without_offers_to_keep_one_ruble()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, 1, "+79990003101", bonusBalance: 200m);
        await db.SaveChangesAsync();

        var result = await CalculateAsync(db, "+79990003101", 100m, requestedBonuses: 100m, couponCode: null);

        Assert.Equal(99m, result.SpentBonuses);
        Assert.Equal(1m, result.FinalAmount);
        Assert.Contains(result.Warnings ?? Array.Empty<string>(), x => x.Contains("минимум 1 рубль", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Calculate_should_allow_one_ruble_payment_when_discount_and_bonuses_are_capped_together()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, 1, "+79990003102", bonusBalance: 100m);
        db.Offers.Add(Offer(1, "Половина", "Percent", 50m, ownerId: null, code: null));
        await db.SaveChangesAsync();

        var result = await CalculateAsync(db, "+79990003102", 100m, requestedBonuses: 80m, couponCode: null);

        Assert.Equal(50m, result.DiscountAmount);
        Assert.Equal(49m, result.SpentBonuses);
        Assert.Equal(1m, result.FinalAmount);
        Assert.Contains(result.Warnings ?? Array.Empty<string>(), x => x.Contains("Списание бонусов ограничено", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Calculate_should_publish_detailed_failure_when_coupon_not_found()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, 1, "+79990003004", bonusBalance: 0m);
        await db.SaveChangesAsync();

        var failure = await CalculateFailureAsync(db, "+79990003004", 100m, "NO_SUCH_CODE");

        Assert.Equal("coupon_not_applicable", failure.ErrorCode);
        Assert.Contains("NO_SUCH_CODE", failure.ErrorMessage);
        Assert.Contains("не найден", failure.ErrorMessage);
    }

    [Fact]
    public async Task Calculate_should_publish_detailed_failure_when_coupon_belongs_to_other_customer()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, 1, "+79990003005", bonusBalance: 0m);
        SeedCustomer(db, 2, "+79990003006", bonusBalance: 0m);
        db.Offers.Add(Offer(1, "Чужой купон", "Fixed", 10m, ownerId: 2, code: "OTHER10", minReceiptAmount: 11m));
        await db.SaveChangesAsync();

        var failure = await CalculateFailureAsync(db, "+79990003005", 100m, "OTHER10");

        Assert.Contains("другим покупателем", failure.ErrorMessage);
    }

    [Fact]
    public async Task Calculate_should_publish_detailed_failure_when_coupon_min_receipt_is_not_reached()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, 1, "+79990003007", bonusBalance: 0m);
        db.Offers.Add(Offer(1, "Минимум 500", "Fixed", 50m, ownerId: 1, code: "MIN500", minReceiptAmount: 500m));
        await db.SaveChangesAsync();

        var failure = await CalculateFailureAsync(db, "+79990003007", 100m, "MIN500");

        Assert.Contains("минимальная сумма чека 500", failure.ErrorMessage);
        Assert.Contains("текущая сумма 100", failure.ErrorMessage);
    }

    [Fact]
    public async Task Calculate_should_publish_detailed_failure_when_coupon_product_is_absent()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, 1, "+79990003008", bonusBalance: 0m);
        db.Offers.Add(Offer(1, "Товарный купон", "Fixed", 10m, ownerId: 1, code: "PRODUCT10", minReceiptAmount: 11m, applicability: "Product", targetProductId: 99));
        await db.SaveChangesAsync();

        var failure = await CalculateFailureAsync(db, "+79990003008", 100m, "PRODUCT10");

        Assert.Contains("нет товара №99", failure.ErrorMessage);
    }

    [Fact]
    public async Task Calculate_should_publish_detailed_failure_when_coupon_category_is_absent()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, 1, "+79990003009", bonusBalance: 0m);
        db.Offers.Add(Offer(1, "Категорийный купон", "Fixed", 10m, ownerId: 1, code: "CAT10", minReceiptAmount: 11m, applicability: "Category", targetCategoryId: 77));
        await db.SaveChangesAsync();

        var failure = await CalculateFailureAsync(db, "+79990003009", 100m, "CAT10");

        Assert.Contains("нет товаров категории №77", failure.ErrorMessage);
    }

    [Fact]
    public async Task Calculate_should_publish_detailed_failure_when_coupon_is_archived()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, 1, "+79990003010", bonusBalance: 0m);
        db.Offers.Add(Offer(1, "Архивный купон", "Fixed", 10m, ownerId: 1, code: "ARCH10", status: "Archived", minReceiptAmount: 11m));
        await db.SaveChangesAsync();

        var failure = await CalculateFailureAsync(db, "+79990003010", 100m, "ARCH10");

        Assert.Contains("не активен", failure.ErrorMessage);
    }

    [Fact]
    public async Task Calculate_should_reject_legacy_fixed_coupon_that_would_zero_applicable_amount()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, 1, "+79990003011", bonusBalance: 0m);
        db.Offers.Add(Offer(1, "Старый неверный купон", "Fixed", 100m, ownerId: 1, code: "ZERO100", minReceiptAmount: 0m));
        await db.SaveChangesAsync();

        var failure = await CalculateFailureAsync(db, "+79990003011", 100m, "ZERO100");

        Assert.Contains("не может полностью закрыть", failure.ErrorMessage);
        Assert.Contains("минимум 1 рубль", failure.ErrorMessage);
    }

    [Fact]
    public void CreateOfferRequest_should_reject_one_hundred_percent_discount()
    {
        var request = ValidOffer(discountType: "Percent", discountValue: 100m);

        var ex = Assert.Throws<ValidationExceptionEx>(() => request.Validate());

        Assert.Contains("100% запрещена", ex.Message);
    }

    [Fact]
    public void CreateOfferRequest_should_reject_fixed_discount_when_min_receipt_does_not_leave_one_ruble()
    {
        var request = ValidOffer(discountType: "Fixed", discountValue: 100m, minReceiptAmount: 100m);

        var ex = Assert.Throws<ValidationExceptionEx>(() => request.Validate());

        Assert.Contains("минимум на 1 рубль", ex.Message);
    }

    [Fact]
    public void CreateOfferRequest_should_accept_fixed_discount_when_min_receipt_leaves_one_ruble()
    {
        var request = ValidOffer(discountType: "Fixed", discountValue: 100m, minReceiptAmount: 101m);

        request.Validate();
    }

    [Fact]
    public void CreateOfferRequest_should_accept_discount_less_than_one_hundred_percent()
    {
        var request = ValidOffer(discountType: "Percent", discountValue: 99.99m, minReceiptAmount: 0m);

        request.Validate();
    }

    [Theory]
    [InlineData("ABC")]
    [InlineData("_ABC")]
    [InlineData("ПРОМО10")]
    [InlineData("BAD CODE")]
    public void CreateOfferRequest_should_reject_invalid_coupon_code_format(string code)
    {
        var request = ValidOffer(code: code, ownerCustomerId: 1, minReceiptAmount: 11m);

        var ex = Assert.Throws<ValidationExceptionEx>(() => request.Validate());

        Assert.Contains("Промокод должен содержать", ex.Message);
    }

    [Fact]
    public async Task OfferService_should_reject_duplicate_coupon_code_on_create()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, 1, "+79990003012", bonusBalance: 0m);
        db.Offers.Add(Offer(1, "Первый купон", "Fixed", 10m, ownerId: 1, code: "DUP10", minReceiptAmount: 11m));
        await db.SaveChangesAsync();
        var service = new OfferService(db, new FakeLoyaltySmsService());

        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(
            ValidOffer(code: "dup10", ownerCustomerId: 1, discountType: "Fixed", discountValue: 5m, minReceiptAmount: 6m),
            "manager",
            "Manager",
            CancellationToken.None));

        Assert.Equal("coupon_code_exists", ex.Code);
    }

    [Fact]
    public async Task OfferService_should_allow_update_with_same_coupon_code_for_same_offer()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, 1, "+79990003013", bonusBalance: 0m);
        db.Offers.Add(Offer(1, "Купон", "Fixed", 10m, ownerId: 1, code: "SAME10", minReceiptAmount: 11m));
        await db.SaveChangesAsync();
        var service = new OfferService(db, new FakeLoyaltySmsService());

        var updated = await service.UpdateAsync(
            1,
            ValidOffer(code: "SAME10", ownerCustomerId: 1, discountType: "Fixed", discountValue: 9m, minReceiptAmount: 10m),
            "manager",
            "Manager",
            CancellationToken.None);

        Assert.Equal("SAME10", updated.Code);
        Assert.Equal(9m, updated.DiscountValue);
    }

    [Fact]
    public async Task OfferService_should_reject_duplicate_coupon_code_on_update()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        SeedCustomer(db, 1, "+79990003014", bonusBalance: 0m);
        db.Offers.AddRange(
            Offer(1, "Первый", "Fixed", 10m, ownerId: 1, code: "FIRST10", minReceiptAmount: 11m),
            Offer(2, "Второй", "Fixed", 20m, ownerId: 1, code: "SECOND20", minReceiptAmount: 21m));
        await db.SaveChangesAsync();
        var service = new OfferService(db, new FakeLoyaltySmsService());

        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.UpdateAsync(
            2,
            ValidOffer(code: "FIRST10", ownerCustomerId: 1, discountType: "Fixed", discountValue: 5m, minReceiptAmount: 6m),
            "manager",
            "Manager",
            CancellationToken.None));

        Assert.Equal("coupon_code_exists", ex.Code);
    }

    private static async Task<CalculateReceiptResult> CalculateAsync(
        LoyaltyServer.Infrastructure.Persistence.LoyaltyDbContext db,
        string phone,
        decimal initialAmount,
        decimal requestedBonuses,
        string? couponCode)
    {
        var publisher = new FakeLoyaltyPublisher();
        var service = CreateWorkflow(db, publisher);
        await service.HandleCalculateAsync("corr", Command(phone, initialAmount, requestedBonuses, couponCode), CancellationToken.None);
        return JsonSerializer.Deserialize<CalculateReceiptResult>(publisher.Messages.Single().PayloadJson)!;
    }

    private static async Task<LoyaltyFailedEvent> CalculateFailureAsync(
        LoyaltyServer.Infrastructure.Persistence.LoyaltyDbContext db,
        string phone,
        decimal initialAmount,
        string couponCode)
    {
        var publisher = new FakeLoyaltyPublisher();
        var service = CreateWorkflow(db, publisher);
        await service.HandleCalculateAsync("corr", Command(phone, initialAmount, 0m, couponCode), CancellationToken.None);
        var message = publisher.Messages.Single();
        Assert.Equal("LoyaltyFailedEvent", message.MessageType);
        return JsonSerializer.Deserialize<LoyaltyFailedEvent>(message.PayloadJson)!;
    }

    private static LoyaltyWorkflowService CreateWorkflow(LoyaltyServer.Infrastructure.Persistence.LoyaltyDbContext db, FakeLoyaltyPublisher publisher)
        => new(db, publisher, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

    private static CalculateLoyaltyCommand Command(string phone, decimal initialAmount, decimal requestedBonuses, string? couponCode)
        => new(
            500,
            1,
            "POS-01",
            phone,
            initialAmount,
            couponCode,
            requestedBonuses,
            "WS-01",
            new[] { new SaleItemDto(1, 1m, initialAmount, 1) });

    private static void SeedCustomer(LoyaltyServer.Infrastructure.Persistence.LoyaltyDbContext db, int id, string phone, decimal bonusBalance)
        => db.Customers.Add(new Customer { Id = id, Phone = phone, Name = $"Клиент {id}", BonusBalance = bonusBalance, CreatedAt = DateTime.UtcNow });

    private static Offer Offer(
        int id,
        string name,
        string discountType,
        decimal discountValue,
        int? ownerId,
        string? code,
        string status = "Active",
        decimal minReceiptAmount = 0m,
        string applicability = "AllReceipt",
        int? targetProductId = null,
        int? targetCategoryId = null)
        => new()
        {
            Id = id,
            StatusType = status,
            Code = code,
            OwnerCustomerId = ownerId,
            Name = name,
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(5),
            DiscountType = discountType,
            DiscountValue = discountValue,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = applicability,
            TargetProductId = targetProductId,
            TargetCategoryId = targetCategoryId,
            MinReceiptAmount = minReceiptAmount,
            CreatedAt = DateTime.UtcNow
        };

    private static CreateOfferRequest ValidOffer(
        string statusType = "Active",
        string? code = null,
        int? ownerCustomerId = null,
        string discountType = "Fixed",
        decimal discountValue = 10m,
        decimal minReceiptAmount = 11m)
        => new(
            statusType,
            code,
            ownerCustomerId,
            "Проверочная акция",
            "Описание",
            DateTime.UtcNow.AddDays(-1),
            DateTime.UtcNow.AddDays(5),
            discountType,
            discountValue,
            "Fixed",
            0m,
            "AllReceipt",
            null,
            null,
            minReceiptAmount);
}
