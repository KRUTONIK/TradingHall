using System.Text.Json;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Concurrency;
using LoyaltyServer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace TradingHallTests.LoyaltyServerTests.UnitTests;

public sealed class LoyaltyServerAdditionalServiceTests
{
    [Fact]
    public async Task Register_should_reject_phone_even_when_existing_customer_is_deleted()
    {
        await using var db = CreateDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990002001", Name = "Удалённый", IsDeleted = true, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var service = CreateCustomerService(db);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.RegisterAsync(new CustomerRegisterRequest("+79990002001", "Новый"), CancellationToken.None));

        Assert.Equal("customer_exists", ex.Code);
        Assert.Single(db.Customers);
    }

    [Fact]
    public async Task Register_should_trim_name_write_audit_and_send_welcome_text()
    {
        await using var db = CreateDb();
        var sms = new FakeSmsService();
        var service = CreateCustomerService(db, sms);

        var customer = await service.RegisterAsync(new CustomerRegisterRequest("+79990002002", "  Анна Петрова  "), CancellationToken.None);

        Assert.Equal("Анна Петрова", customer.Name);
        Assert.Equal("Registered", db.AuditLogs.Single().Action);
        var message = Assert.Single(sms.Texts);
        Assert.Equal("welcome", message.Type);
        Assert.Contains("Анна Петрова", message.Text);
    }

    [Fact]
    public async Task GetHistory_should_prefer_bonus_ledger_over_legacy_purchase_fallback()
    {
        await using var db = CreateDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990002003", Name = "Иван", BonusBalance = 100m, CreatedAt = DateTime.UtcNow });
        db.Purchases.Add(new Purchase { Id = 1, CustomerId = 1, CashierId = 1, SpentBonuses = 10m, EarnedBonuses = 5m, CreatedAt = DateTime.UtcNow });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 1, Status = "Confirmed", UpdatedAt = DateTime.UtcNow, WorkstationCode = "WS", CorrelationId = "c" });
        db.BonusOperations.Add(new BonusOperation
        {
            Id = Guid.NewGuid(),
            CustomerId = 1,
            PurchaseId = 1,
            OperationType = "ManualAccrual",
            Amount = 33m,
            BalanceBefore = 67m,
            BalanceAfter = 100m,
            Source = "ManualAdjustment",
            Description = "Компенсация",
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        var service = CreateCustomerService(db);

        var history = await service.GetHistoryAsync("+79990002003", CancellationToken.None);

        var item = Assert.Single(history);
        Assert.Equal("ManualAccrual", item.OperationType);
        Assert.Equal(33m, item.Amount);
    }

    [Fact]
    public async Task GetHistory_legacy_fallback_should_include_only_confirmed_non_deleted_purchases()
    {
        await using var db = CreateDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990002004", Name = "Иван", BonusBalance = 100m, CreatedAt = DateTime.UtcNow });
        db.Purchases.AddRange(
            new Purchase { Id = 1, CustomerId = 1, CashierId = 1, SpentBonuses = 10m, EarnedBonuses = 5m, CreatedAt = DateTime.UtcNow.AddMinutes(-1) },
            new Purchase { Id = 2, CustomerId = 1, CashierId = 1, SpentBonuses = 99m, EarnedBonuses = 0m, CreatedAt = DateTime.UtcNow, IsDeleted = true },
            new Purchase { Id = 3, CustomerId = 1, CashierId = 1, SpentBonuses = 0m, EarnedBonuses = 99m, CreatedAt = DateTime.UtcNow });
        db.PurchaseProcessingStates.AddRange(
            new PurchaseProcessingState { PurchaseId = 1, Status = "Confirmed", UpdatedAt = DateTime.UtcNow, WorkstationCode = "WS", CorrelationId = "c1" },
            new PurchaseProcessingState { PurchaseId = 2, Status = "Confirmed", UpdatedAt = DateTime.UtcNow, WorkstationCode = "WS", CorrelationId = "c2" },
            new PurchaseProcessingState { PurchaseId = 3, Status = "Calculated", UpdatedAt = DateTime.UtcNow, WorkstationCode = "WS", CorrelationId = "c3" });
        await db.SaveChangesAsync();
        var service = CreateCustomerService(db);

        var history = await service.GetHistoryAsync("+79990002004", CancellationToken.None);

        Assert.Equal(2, history.Count);
        Assert.Contains(history, x => x.OperationType == "Redeem" && x.Amount == -10m);
        Assert.Contains(history, x => x.OperationType == "Accrual" && x.Amount == 5m);
        Assert.DoesNotContain(history, x => x.PurchaseId == 2 || x.PurchaseId == 3);
    }

    [Fact]
    public async Task RequestPhoneChange_should_store_payload_audit_and_send_code_to_new_phone()
    {
        await using var db = CreateDb();
        var sms = new FakeSmsService();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990002005", Name = "Иван", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var service = CreateCustomerService(db, sms);

        await service.RequestPhoneChangeAsync(new RequestPhoneChangeRequest("+79990002005", "Иван", "+79990002006"), CancellationToken.None);

        var challenge = Assert.Single(db.SmsChallenges);
        Assert.Equal("+79990002006", challenge.Phone);
        Assert.Equal("change-phone", challenge.Purpose);
        Assert.False(challenge.IsUsed);
        var original = JsonSerializer.Deserialize<RequestPhoneChangeRequest>(challenge.PayloadJson!)!;
        Assert.Equal("+79990002005", original.OldPhone);
        Assert.Equal("PhoneChangeRequested", db.AuditLogs.Single().Action);
        Assert.Equal(challenge.Code, sms.Codes.Single().Code);
    }

    [Fact]
    public async Task ConfirmPhoneChange_should_use_latest_unused_challenge()
    {
        await using var db = CreateDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990002007", Name = "Иван", CreatedAt = DateTime.UtcNow });
        db.SmsChallenges.AddRange(
            Challenge("+79990002008", "111111", DateTime.UtcNow.AddMinutes(-5), new RequestPhoneChangeRequest("+79990002007", "Иван", "+79990002008")),
            Challenge("+79990002008", "222222", DateTime.UtcNow, new RequestPhoneChangeRequest("+79990002007", "Иван", "+79990002008")));
        await db.SaveChangesAsync();
        var service = CreateCustomerService(db);

        var changed = await service.ConfirmPhoneChangeAsync(new ConfirmPhoneChangeRequest("+79990002007", "Иван", "+79990002008", "222222"), CancellationToken.None);

        Assert.Equal("+79990002008", changed.Phone);
        Assert.True(db.SmsChallenges.Single(x => x.Code == "222222").IsUsed);
        Assert.False(db.SmsChallenges.Single(x => x.Code == "111111").IsUsed);
        Assert.Equal("PhoneChanged", db.AuditLogs.Single().Action);
    }

    [Fact]
    public async Task ConfirmPhoneChange_should_reject_when_confirmation_parameters_do_not_match_original_request()
    {
        await using var db = CreateDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990002009", Name = "Иван", CreatedAt = DateTime.UtcNow });
        db.SmsChallenges.Add(Challenge("+79990002010", "123456", DateTime.UtcNow, new RequestPhoneChangeRequest("+79990002999", "Иван", "+79990002010")));
        await db.SaveChangesAsync();
        var service = CreateCustomerService(db);

        await Assert.ThrowsAsync<ValidationExceptionEx>(() => service.ConfirmPhoneChangeAsync(
            new ConfirmPhoneChangeRequest("+79990002009", "Иван", "+79990002010", "123456"),
            CancellationToken.None));

        Assert.Equal("+79990002009", db.Customers.Single().Phone);
        Assert.False(db.SmsChallenges.Single().IsUsed);
    }

    [Fact]
    public async Task AdjustBalance_should_round_result_and_create_manual_redeem_operation()
    {
        await using var db = CreateDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990002012", Name = "Иван", BonusBalance = 100.005m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var service = CreateCustomerService(db);

        var changed = await service.AdjustBalanceAsync(new AdjustBalanceRequest("+79990002012", -0.004m, "Округление"), "manager", "Manager", CancellationToken.None);

        Assert.Equal(100.00m, changed.BonusBalance);
        var op = Assert.Single(db.BonusOperations);
        Assert.Equal("ManualRedeem", op.OperationType);
        Assert.Equal(-0.004m, op.Amount);
        Assert.Equal(100.005m, op.BalanceBefore);
        Assert.Equal(100.00m, op.BalanceAfter);
        Assert.Equal("BalanceAdjusted", db.AuditLogs.Single().Action);
    }

    [Fact]
    public async Task AdjustBalance_should_reject_negative_final_balance_without_writing_ledger()
    {
        await using var db = CreateDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990002013", Name = "Иван", BonusBalance = 10m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var service = CreateCustomerService(db);

        await Assert.ThrowsAsync<ValidationExceptionEx>(() => service.AdjustBalanceAsync(new AdjustBalanceRequest("+79990002013", -11m, "Списание"), "manager", "Manager", CancellationToken.None));

        Assert.Equal(10m, db.Customers.Single().BonusBalance);
        Assert.Empty(db.BonusOperations);
        Assert.Empty(db.AuditLogs);
    }

    [Fact]
    public async Task OfferService_should_create_coupon_by_owner_phone_uppercase_code_and_notify_customer()
    {
        await using var db = CreateDb();
        var sms = new FakeSmsService();
        db.Customers.Add(new Customer { Id = 7, Phone = "+79990002014", Name = "Анна", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var service = new OfferService(db, sms);

        var offer = await service.CreateAsync(
            new CreateOfferRequest(
                "Active",
                "  vip50  ",
                null,
                " VIP купон ",
                " Персонально ",
                DateTime.UtcNow.AddDays(-1),
                DateTime.UtcNow.AddDays(5),
                "Fixed",
                50m,
                "Fixed",
                0m,
                "AllReceipt",
                null,
                null,
                51m) { OwnerCustomerPhone = "+79990002014" },
            "manager",
            "Manager",
            CancellationToken.None);

        Assert.Equal("VIP50", offer.Code);
        Assert.Equal(7, offer.OwnerCustomerId);
        Assert.Equal("+79990002014", offer.OwnerCustomerPhone);
        Assert.Equal("VIP купон", offer.Name);
        Assert.Equal("Персонально", offer.Description);
        Assert.Contains("VIP50", sms.Texts.Single().Text);
        Assert.Equal("Created", db.AuditLogs.Single().Action);
    }

    [Fact]
    public async Task OfferService_should_include_only_relevant_active_offers_for_customer()
    {
        await using var db = CreateDb();
        db.Customers.AddRange(
            new Customer { Id = 1, Phone = "+79990002015", Name = "Иван", CreatedAt = DateTime.UtcNow },
            new Customer { Id = 2, Phone = "+79990002016", Name = "Анна", CreatedAt = DateTime.UtcNow });
        db.Offers.AddRange(
            Offer(1, "Global", ownerId: null, code: null),
            Offer(2, "PersonalNoCode", ownerId: 1, code: null),
            Offer(3, "OwnCoupon", ownerId: 1, code: "OWN"),
            Offer(4, "OtherCoupon", ownerId: 2, code: "OTHER"),
            Offer(5, "Archived", ownerId: null, code: null, status: "Archived"));
        await db.SaveChangesAsync();
        var service = new OfferService(db, new FakeSmsService());

        var offers = await service.GetActiveForCustomerAsync("+79990002015", CancellationToken.None);

        Assert.Equal(new[] { 1, 2, 3 }, offers.Select(x => x.Id).OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task OfferService_should_archive_invalid_statuses_during_catalog_loading()
    {
        await using var db = CreateDb();
        db.Offers.AddRange(
            Offer(1, "Draft", ownerId: null, code: null, status: "Draft"),
            Offer(2, "Active", ownerId: null, code: null, status: "Active"));
        await db.SaveChangesAsync();
        var service = new OfferService(db, new FakeSmsService());

        var catalog = await service.GetCatalogAsync(CancellationToken.None);

        Assert.Contains(catalog, x => x.Id == 1 && x.StatusType == "Archived");
        Assert.Contains(db.AuditLogs, x => x.EntityId == "1" && x.Action == "InvalidStatusArchived");
    }

    [Fact]
    public async Task OfferService_should_load_reference_names_but_still_return_catalog_when_erp_fails()
    {
        await using var db = CreateDb();
        db.Offers.Add(new Offer
        {
            Id = 1,
            StatusType = "Active",
            Name = "Категория",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(5),
            DiscountType = "Percent",
            DiscountValue = 10m,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = "Category",
            TargetCategoryId = 3,
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        var service = new OfferService(db, new FakeSmsService(), new ThrowingErpClient());

        var catalog = await service.GetCatalogAsync(CancellationToken.None);

        var offer = Assert.Single(catalog);
        Assert.Null(offer.TargetCategoryName);
        Assert.Equal("Категория №3", offer.TargetText);
    }

    [Fact]
    public async Task ReportsService_should_filter_deleted_data_and_sort_by_purchase_count_then_name()
    {
        await using var db = CreateDb();
        var from = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var to = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc);
        db.Customers.AddRange(
            new Customer { Id = 1, Phone = "+79990002017", Name = "Борис", BonusBalance = 100m, CreatedAt = DateTime.UtcNow },
            new Customer { Id = 2, Phone = "+79990002018", Name = "Анна", BonusBalance = 200m, CreatedAt = DateTime.UtcNow },
            new Customer { Id = 3, Phone = "+79990002019", Name = "Удалённый", IsDeleted = true, BonusBalance = 300m, CreatedAt = DateTime.UtcNow });
        db.Purchases.AddRange(
            new Purchase { Id = 1, CustomerId = 1, CashierId = 1, SpentBonuses = 10m, EarnedBonuses = 5m, CreatedAt = from.AddDays(1) },
            new Purchase { Id = 2, CustomerId = 1, CashierId = 1, SpentBonuses = 20m, EarnedBonuses = 15m, CreatedAt = from.AddDays(2) },
            new Purchase { Id = 3, CustomerId = 2, CashierId = 1, SpentBonuses = 0m, EarnedBonuses = 8m, CreatedAt = from.AddDays(3) },
            new Purchase { Id = 4, CustomerId = 2, CashierId = 1, SpentBonuses = 99m, EarnedBonuses = 99m, CreatedAt = to.AddDays(1) },
            new Purchase { Id = 5, CustomerId = 3, CashierId = 1, SpentBonuses = 99m, EarnedBonuses = 99m, CreatedAt = from.AddDays(1) },
            new Purchase { Id = 6, CustomerId = 1, CashierId = 1, SpentBonuses = 99m, EarnedBonuses = 99m, CreatedAt = from.AddDays(1), IsDeleted = true });
        await db.SaveChangesAsync();
        var service = new ReportsService(db);

        var rows = (await service.GetCustomerActivityAsync(from, to, CancellationToken.None)).ToList();

        Assert.Equal(new[] { "Борис", "Анна" }, rows.Select(x => x.Name).ToArray());
        Assert.Equal(2, rows[0].PurchasesCount);
        Assert.Equal(20m, rows[0].EarnedBonuses);
        Assert.Equal(30m, rows[0].SpentBonuses);
        Assert.Equal(1, rows[1].PurchasesCount);
    }

    [Fact]
    public async Task ExportCustomerActivityCsv_should_escape_semicolons_and_quotes()
    {
        await using var db = CreateDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990002020", Name = "Иван; \"VIP\"", BonusBalance = 10m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var service = new ReportsService(db);

        var csv = await service.ExportCustomerActivityCsvAsync(null, null, CancellationToken.None);

        Assert.Contains("\"Иван; \"\"VIP\"\"\"", csv);
        Assert.StartsWith("Id;Имя;Телефон", csv);
    }

    [Fact]
    public async Task TerminalService_should_reject_deleted_customer()
    {
        await using var db = CreateDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990002021", Name = "Иван", BonusBalance = 12m, IsDeleted = true, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var service = new TerminalService(db);

        var ex = await Assert.ThrowsAsync<NotFoundException>(() => service.GetTerminalInfoAsync("+79990002021", CancellationToken.None));

        Assert.Equal("customer_not_found", ex.Code);
    }


    [Fact]
    public async Task GetHistory_should_filter_ledger_operations_by_requested_period()
    {
        await using var db = CreateDb();
        var start = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2026, 5, 10, 0, 0, 0, DateTimeKind.Utc);
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990002022", Name = "Иван", BonusBalance = 100m, CreatedAt = DateTime.UtcNow });
        db.BonusOperations.AddRange(
            new BonusOperation
            {
                Id = Guid.NewGuid(),
                CustomerId = 1,
                OperationType = "ManualAccrual",
                Amount = 10m,
                BalanceBefore = 90m,
                BalanceAfter = 100m,
                Source = "ManualAdjustment",
                Description = "В периоде",
                CreatedAt = start.AddDays(2)
            },
            new BonusOperation
            {
                Id = Guid.NewGuid(),
                CustomerId = 1,
                OperationType = "ManualAccrual",
                Amount = 99m,
                BalanceBefore = 1m,
                BalanceAfter = 100m,
                Source = "ManualAdjustment",
                Description = "Вне периода",
                CreatedAt = start.AddDays(-1)
            });
        await db.SaveChangesAsync();
        var service = CreateCustomerService(db);

        var history = await service.GetHistoryAsync("+79990002022", start, end, CancellationToken.None);

        var item = Assert.Single(history);
        Assert.Equal("В периоде", item.Description);
    }

    [Fact]
    public async Task GetHistory_should_reject_invalid_period()
    {
        await using var db = CreateDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990002023", Name = "Иван", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var service = CreateCustomerService(db);
        var date = new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);

        await Assert.ThrowsAsync<ValidationExceptionEx>(() => service.GetHistoryAsync("+79990002023", date, date, CancellationToken.None));
    }

    [Theory]
    [InlineData("+7")]
    [InlineData("79990001122")]
    [InlineData("+7999000112")]
    public async Task Customer_requests_should_reject_phone_outside_program_format(string phone)
    {
        await using var db = CreateDb();
        var service = CreateCustomerService(db);

        await Assert.ThrowsAsync<ValidationExceptionEx>(() => service.GetByPhoneAsync(phone, CancellationToken.None));
    }

    private static LoyaltyDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<LoyaltyDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new LoyaltyDbContext(options);
    }

    private static CustomerService CreateCustomerService(LoyaltyDbContext db, FakeSmsService? sms = null)
        => new(db, sms ?? new FakeSmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

    private static SmsChallenge Challenge(string phone, string code, DateTime createdAt, RequestPhoneChangeRequest request)
        => new()
        {
            Id = Guid.NewGuid(),
            Phone = phone,
            Purpose = "change-phone",
            Code = code,
            PayloadJson = JsonSerializer.Serialize(request),
            ExpiresAt = DateTime.UtcNow.AddMinutes(10),
            CreatedAt = createdAt
        };

    private static Offer Offer(int id, string name, int? ownerId, string? code, string status = "Active")
        => new()
        {
            Id = id,
            StatusType = status,
            Code = code,
            OwnerCustomerId = ownerId,
            Name = name,
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(10),
            DiscountType = "Percent",
            DiscountValue = 10m,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = "AllReceipt",
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow
        };

    private sealed class ThrowingErpClient : LoyaltyServer.Application.Abstractions.ITradingHallErpClient
    {
        public Task<CashierMirrorDto> CashierLoginAsync(string login, string password, CancellationToken cancellationToken)
            => throw new InvalidOperationException("ERP unavailable");

        public Task<EnsureWorkstationResponse> AttachWorkstationAsync(string workstationCode, string machineName, CancellationToken cancellationToken)
            => throw new InvalidOperationException("ERP unavailable");

        public Task<IReadOnlyCollection<ProductReferenceDto>> GetProductsAsync(string accessToken, CancellationToken cancellationToken)
            => throw new InvalidOperationException("ERP unavailable");

        public Task<IReadOnlyCollection<CategoryReferenceDto>> GetCategoriesAsync(string accessToken, CancellationToken cancellationToken)
            => throw new InvalidOperationException("ERP unavailable");

        public Task<bool> PingAsync(CancellationToken cancellationToken) => Task.FromResult(false);
    }
}
