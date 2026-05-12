using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Concurrency;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class CustomerHistoryAndReportsServerTests
{
    [Fact]
    public async Task Manual_adjustment_should_update_balance_and_write_bonus_operation_and_audit()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", BonusBalance = 10m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new CustomerService(db, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        var result = await service.AdjustBalanceAsync(new AdjustBalanceRequest("+79990001122", 15.50m, "Компенсация"), "manager", "Manager", CancellationToken.None);

        Assert.Equal(25.50m, result.BonusBalance);
        var operation = db.BonusOperations.Single();
        Assert.Equal("ManualAccrual", operation.OperationType);
        Assert.Equal(15.50m, operation.Amount);
        Assert.Equal(10m, operation.BalanceBefore);
        Assert.Equal(25.50m, operation.BalanceAfter);
        Assert.Equal("ManualAdjustment", operation.Source);
        Assert.Contains(db.AuditLogs, x => x.Action == "BalanceAdjusted");
    }

    [Fact]
    public async Task Manual_adjustment_should_reject_operation_that_would_make_negative_balance()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", BonusBalance = 10m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new CustomerService(db, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        await Assert.ThrowsAsync<ValidationExceptionEx>(() => service.AdjustBalanceAsync(new AdjustBalanceRequest("+79990001122", -10.01m, "Ошибка"), "manager", "Manager", CancellationToken.None));

        Assert.Equal(10m, db.Customers.Single().BonusBalance);
        Assert.Empty(db.BonusOperations);
        Assert.Empty(db.AuditLogs);
    }

    [Fact]
    public async Task History_should_return_bonus_operations_in_descending_order()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var now = DateTime.UtcNow;
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", BonusBalance = 30m, CreatedAt = now });
        db.BonusOperations.AddRange(
            new BonusOperation { Id = Guid.NewGuid(), CustomerId = 1, OperationType = "ManualAccrual", Amount = 10m, BalanceBefore = 0m, BalanceAfter = 10m, Source = "ManualAdjustment", Description = "Первая", CreatedAt = now.AddMinutes(-10) },
            new BonusOperation { Id = Guid.NewGuid(), CustomerId = 1, OperationType = "Accrual", Amount = 20m, BalanceBefore = 10m, BalanceAfter = 30m, Source = "Purchase", Description = "Вторая", CreatedAt = now.AddMinutes(-1) });
        await db.SaveChangesAsync();

        var service = new CustomerService(db, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        var history = await service.GetHistoryAsync("+79990001122", CancellationToken.None);

        Assert.Equal(2, history.Count);
        Assert.Equal("Вторая", history.First().Description);
        Assert.Equal("Первая", history.Last().Description);
    }

    [Fact]
    public async Task History_should_fallback_to_legacy_confirmed_purchases_when_ledger_is_empty()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", BonusBalance = 30m, CreatedAt = DateTime.UtcNow });
        db.Purchases.Add(new Purchase { Id = 10, CustomerId = 1, CashierId = 7, SpentBonuses = 3m, EarnedBonuses = 9m, CreatedAt = DateTime.UtcNow.AddMinutes(-5) });
        db.PurchaseProcessingStates.Add(new PurchaseProcessingState { PurchaseId = 10, Status = "Confirmed", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new CustomerService(db, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        var history = await service.GetHistoryAsync("+79990001122", CancellationToken.None);

        Assert.Equal(2, history.Count);
        Assert.Contains(history, x => x.OperationType == "Redeem" && x.Amount == -3m);
        Assert.Contains(history, x => x.OperationType == "Accrual" && x.Amount == 9m);
    }

    [Fact]
    public async Task History_should_throw_for_deleted_or_unknown_customer()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", IsDeleted = true, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new CustomerService(db, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetHistoryAsync("+79990001122", CancellationToken.None));
    }

    [Fact]
    public async Task Phone_change_should_create_challenge_and_confirm_should_change_phone_once()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var sms = new FakeLoyaltySmsService();
        var service = new CustomerService(db, sms, new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        await service.RequestPhoneChangeAsync(new RequestPhoneChangeRequest("+79990001122", "Иван", "+79990002233"), CancellationToken.None);
        var code = sms.SentCodes.Single().Code;
        var result = await service.ConfirmPhoneChangeAsync(new ConfirmPhoneChangeRequest("+79990001122", "Иван", "+79990002233", code), CancellationToken.None);

        Assert.Equal("+79990002233", result.Phone);
        Assert.True(db.SmsChallenges.Single().IsUsed);
        Assert.Contains(db.AuditLogs, x => x.Action == "PhoneChangeRequested");
        Assert.Contains(db.AuditLogs, x => x.Action == "PhoneChanged");
    }

    [Fact]
    public async Task Phone_change_confirm_should_reject_mismatched_original_request_payload()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", CreatedAt = DateTime.UtcNow });
        db.SmsChallenges.Add(new SmsChallenge
        {
            Id = Guid.NewGuid(),
            Phone = "+79990002233",
            Purpose = "change-phone",
            Code = "123456",
            PayloadJson = "{\"oldPhone\":\"+79990001122\",\"name\":\"Иван\",\"newPhone\":\"+79990009999\"}",
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new CustomerService(db, new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        await Assert.ThrowsAsync<ValidationExceptionEx>(() => service.ConfirmPhoneChangeAsync(new ConfirmPhoneChangeRequest("+79990001122", "Иван", "+79990002233", "123456"), CancellationToken.None));
    }

    [Fact]
    public async Task Report_should_filter_purchases_by_period_and_keep_customers_without_purchases()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var start = DateTime.UtcNow.Date;
        db.Customers.AddRange(
            new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", BonusBalance = 20m, CreatedAt = start },
            new Customer { Id = 2, Phone = "+79990002233", Name = "Мария", BonusBalance = 5m, CreatedAt = start });
        db.Purchases.AddRange(
            new Purchase { Id = 1, CustomerId = 1, CashierId = 1, SpentBonuses = 1m, EarnedBonuses = 2m, CreatedAt = start.AddHours(1) },
            new Purchase { Id = 2, CustomerId = 1, CashierId = 1, SpentBonuses = 5m, EarnedBonuses = 7m, CreatedAt = start.AddDays(-2) },
            new Purchase { Id = 3, CustomerId = 2, CashierId = 1, SpentBonuses = 10m, EarnedBonuses = 10m, IsDeleted = true, CreatedAt = start.AddHours(2) });
        await db.SaveChangesAsync();

        var service = new ReportsService(db);
        var rows = await service.GetCustomerActivityAsync(start, start.AddDays(1), CancellationToken.None);
        var ivan = rows.Single(x => x.Id == 1);
        var maria = rows.Single(x => x.Id == 2);

        Assert.Equal(1, ivan.PurchasesCount);
        Assert.Equal(2m, ivan.EarnedBonuses);
        Assert.Equal(1m, ivan.SpentBonuses);
        Assert.Equal(0, maria.PurchasesCount);
    }

    [Fact]
    public async Task Report_export_should_be_generated_on_server_and_escape_csv_values()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван; \"VIP\"", BonusBalance = 12.5m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new ReportsService(db);
        var csv = await service.ExportCustomerActivityCsvAsync(null, null, CancellationToken.None);

        Assert.StartsWith("Id;Имя;Телефон;Баланс бонусов;Количество покупок;Начислено бонусов;Списано бонусов", csv);
        Assert.Contains("\"Иван; \"\"VIP\"\"\"", csv);
        Assert.Contains("12.5", csv);
    }
}
