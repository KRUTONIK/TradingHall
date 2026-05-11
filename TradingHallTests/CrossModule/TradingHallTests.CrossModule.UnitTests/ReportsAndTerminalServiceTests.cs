using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class ReportsAndTerminalServiceTests
{
    [Fact]
    public async Task Reports_should_aggregate_customer_activity()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.AddRange(
            new Customer { Id = 1, Phone = "+79990000200", Name = "Анна", BonusBalance = 50m, CreatedAt = DateTime.UtcNow },
            new Customer { Id = 2, Phone = "+79990000201", Name = "Борис", BonusBalance = 10m, CreatedAt = DateTime.UtcNow });
        db.Purchases.AddRange(
            new Purchase { Id = 1, CustomerId = 1, CashierId = 1, EarnedBonuses = 10m, SpentBonuses = 5m, CreatedAt = DateTime.UtcNow },
            new Purchase { Id = 2, CustomerId = 1, CashierId = 1, EarnedBonuses = 15m, SpentBonuses = 3m, CreatedAt = DateTime.UtcNow },
            new Purchase { Id = 3, CustomerId = 2, CashierId = 1, EarnedBonuses = 2m, SpentBonuses = 1m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new ReportsService(db);
        var report = (await service.GetCustomerActivityAsync(null, null, CancellationToken.None)).ToList();

        Assert.Equal(2, report.Count);
        Assert.Equal("Анна", report[0].GetType().GetProperty("Name")!.GetValue(report[0]));
        Assert.Equal(2, report[0].GetType().GetProperty("PurchasesCount")!.GetValue(report[0]));
    }

    [Fact]
    public async Task Terminal_should_return_customer_info_for_display()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990000202", Name = "Клиент", BonusBalance = 77m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new TerminalService(db);
        var result = await service.GetTerminalInfoAsync("+79990000202", CancellationToken.None);

        Assert.Equal("Клиент", result.CustomerName);
        Assert.Equal(77m, result.BonusBalance);
        Assert.Contains("дисплея", result.Message);
    }

    [Fact]
    public async Task Terminal_should_throw_when_customer_not_found()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var service = new TerminalService(db);

        await Assert.ThrowsAsync<NotFoundException>(() => service.GetTerminalInfoAsync("+79990009999", CancellationToken.None));
    }
}
