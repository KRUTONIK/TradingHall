using System.Text.Json;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;
using LoyaltyServer.Infrastructure.Concurrency;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class CustomerServiceTests
{
    [Fact]
    public async Task Register_should_create_customer_without_card_number()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var sms = new FakeLoyaltySmsService();
        var service = new CustomerService(db, sms, new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        var result = await service.RegisterAsync(new CustomerRegisterRequest("+79990000001", "Тест"), CancellationToken.None);

        Assert.Equal("+79990000001", result.Phone);
        Assert.Equal("Тест", result.Name);
        Assert.Equal(0m, result.BonusBalance);
        Assert.Single(sms.SentTexts);
        Assert.Contains("Регистрация", sms.SentTexts.Single().Text);
    }

    [Fact]
    public async Task Register_should_throw_when_phone_already_exists()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Phone = "+79990000001", Name = "Тест", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new CustomerService(db, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.RegisterAsync(new CustomerRegisterRequest("+79990000001", "Другой"), CancellationToken.None));

        Assert.Equal("customer_exists", ex.Code);
    }

    [Fact]
    public async Task GetByPhone_should_return_customer()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer
        {
            Phone = "+79990000004",
            Name = "Анна",
            BonusBalance = 35m,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new CustomerService(db, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        var result = await service.GetByPhoneAsync("+79990000004", CancellationToken.None);

        Assert.Equal("Анна", result.Name);
        Assert.Equal(35m, result.BonusBalance);
    }

    [Fact]
    public async Task GetHistory_should_return_purchases_in_descending_order()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990000005", Name = "Антон", CreatedAt = DateTime.UtcNow });
        db.Purchases.AddRange(
            new Purchase { Id = 1, CustomerId = 1, CashierId = 1, SpentBonuses = 10m, EarnedBonuses = 5m, CreatedAt = DateTime.UtcNow.AddMinutes(-10) },
            new Purchase { Id = 2, CustomerId = 1, CashierId = 1, SpentBonuses = 0m, EarnedBonuses = 7m, CreatedAt = DateTime.UtcNow });
        db.PurchaseProcessingStates.AddRange(
            new PurchaseProcessingState { PurchaseId = 1, Status = "Confirmed", CorrelationId = "h1", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow.AddMinutes(-10) },
            new PurchaseProcessingState { PurchaseId = 2, Status = "Confirmed", CorrelationId = "h2", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new CustomerService(db, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        var history = await service.GetHistoryAsync("+79990000005", CancellationToken.None);
        var items = history.ToList();

        Assert.Equal(3, items.Count);
        Assert.Equal(2, items[0].PurchaseId);
        Assert.Equal("Accrual", items[0].OperationType);
        Assert.Contains(items, x => x.PurchaseId == 1 && x.OperationType == "Redeem");
        Assert.Contains(items, x => x.PurchaseId == 1 && x.OperationType == "Accrual");
    }


    [Fact]
    public async Task GetHistory_should_exclude_rolled_back_purchases()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 10, Phone = "+79990000010", Name = "Елена", CreatedAt = DateTime.UtcNow });
        db.Purchases.AddRange(
            new Purchase { Id = 10, CustomerId = 10, CashierId = 1, SpentBonuses = 10m, EarnedBonuses = 5m, CreatedAt = DateTime.UtcNow.AddMinutes(-5), IsDeleted = false },
            new Purchase { Id = 11, CustomerId = 10, CashierId = 1, SpentBonuses = 15m, EarnedBonuses = 7m, CreatedAt = DateTime.UtcNow, IsDeleted = true });
        db.PurchaseProcessingStates.AddRange(
            new PurchaseProcessingState { PurchaseId = 10, Status = "Confirmed", CorrelationId = "c1", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow },
            new PurchaseProcessingState { PurchaseId = 11, Status = "RolledBack", CorrelationId = "c2", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new CustomerService(db, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        var history = (await service.GetHistoryAsync("+79990000010", CancellationToken.None)).ToList();

        Assert.Equal(2, history.Count);
        Assert.All(history, x => Assert.Equal(10, x.PurchaseId));
        Assert.Contains(history, x => x.OperationType == "Redeem");
        Assert.Contains(history, x => x.OperationType == "Accrual");
    }

    [Fact]
    public async Task Request_and_confirm_phone_change_should_update_phone()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer
        {
            Phone = "+79990000002",
            Name = "Иван",
            BonusBalance = 10m,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var sms = new FakeLoyaltySmsService();
        var service = new CustomerService(db, sms, new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        await service.RequestPhoneChangeAsync(new RequestPhoneChangeRequest("+79990000002", "Иван", "+79990000003"), CancellationToken.None);
        var code = sms.SentCodes.Single().Code;

        var updated = await service.ConfirmPhoneChangeAsync(
            new ConfirmPhoneChangeRequest("+79990000002", "Иван", "+79990000003", code),
            CancellationToken.None);

        Assert.Equal("+79990000003", updated.Phone);
        Assert.NotNull(await db.Customers.SingleOrDefaultAsync(x => x.Phone == "+79990000003"));
    }

    [Fact]
    public async Task RequestPhoneChange_should_throw_when_new_phone_is_already_taken()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.AddRange(
            new Customer { Phone = "+79990000006", Name = "Иван", CreatedAt = DateTime.UtcNow },
            new Customer { Phone = "+79990000007", Name = "Мария", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new CustomerService(db, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.RequestPhoneChangeAsync(new RequestPhoneChangeRequest("+79990000006", "Иван", "+79990000007"), CancellationToken.None));

        Assert.Equal("phone_already_taken", ex.Code);
    }

    [Fact]
    public async Task ConfirmPhoneChange_should_throw_for_wrong_code()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Phone = "+79990000008", Name = "Иван", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var sms = new FakeLoyaltySmsService();
        var service = new CustomerService(db, sms, new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        await service.RequestPhoneChangeAsync(new RequestPhoneChangeRequest("+79990000008", "Иван", "+79990000009"), CancellationToken.None);

        await Assert.ThrowsAsync<UnauthorizedExceptionEx>(() =>
            service.ConfirmPhoneChangeAsync(new ConfirmPhoneChangeRequest("+79990000008", "Иван", "+79990000009", "000000"), CancellationToken.None));
    }

    [Fact]
    public async Task AdjustBalance_should_change_balance_and_write_audit()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Phone = "+79990000010", Name = "Клиент", BonusBalance = 40m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new CustomerService(db, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        var result = await service.AdjustBalanceAsync(new AdjustBalanceRequest("+79990000010", 15m, "Корректировка"), "manager", "Manager", CancellationToken.None);

        Assert.Equal(55m, result.BonusBalance);
        Assert.Contains(db.AuditLogs, x => x.Action == "BalanceAdjusted" && x.PerformedBy == "manager");
    }
}
