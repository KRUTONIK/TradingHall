using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using Xunit;
using LoyaltyServer.Infrastructure.Concurrency;

namespace TradingHallTests.CrossModule.IntegrationTests;

public sealed class ManagerFlowIntegrationTests
{
    [Fact]
    public async Task Manager_use_cases_should_cover_offer_management_balance_adjustment_and_reports()
    {
        await using var db = TestContexts.CreateLoyaltyDb(Guid.NewGuid().ToString());
        var sms = new FakeLoyaltySmsService();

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
            Id = 1,
            CustomerId = 1,
            CashierId = 1,
            SpentBonuses = 5m,
            EarnedBonuses = 15m,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var offerService = new OfferService(db, sms);
        var customerService = new CustomerService(db, sms, new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        var reportsService = new ReportsService(db);

        var offer = await offerService.CreateAsync(
            new CreateOfferRequest(
                "Active",
                "VIP-1",
                1,
                "Персональная акция",
                "Описание",
                DateTime.UtcNow.AddDays(-1),
                DateTime.UtcNow.AddDays(30),
                "Fixed",
                100m,
                "Fixed",
                0m,
                "AllReceipt",
                null,
                null,
                101m),
            "manager",
            "Manager",
            CancellationToken.None);

        Assert.Equal("VIP-1", offer.Code);
        Assert.Single(sms.Texts);

        var updated = await offerService.UpdateAsync(
            offer.Id,
            new CreateOfferRequest(
                "Active",
                "VIP-2",
                1,
                "Обновленная акция",
                "Описание 2",
                DateTime.UtcNow.AddDays(-1),
                DateTime.UtcNow.AddDays(40),
                "Percent",
                15m,
                "Fixed",
                5m,
                "AllReceipt",
                null,
                null,
                100m),
            "manager",
            "Manager",
            CancellationToken.None);

        Assert.Equal("VIP-2", updated.Code);
        Assert.Equal("Percent", updated.DiscountType);

        var adjusted = await customerService.AdjustBalanceAsync(
            new AdjustBalanceRequest("+79990001122", 50m, "Корректировка"),
            "manager",
            "Manager",
            CancellationToken.None);

        Assert.Equal(150m, adjusted.BonusBalance);

        var activeOffers = await offerService.GetActiveForCustomerAsync("+79990001122", CancellationToken.None);
        Assert.Single(activeOffers);

        await offerService.ArchiveAsync(offer.Id, "manager", "Manager", CancellationToken.None);
        var archivedActiveOffers = await offerService.GetActiveForCustomerAsync("+79990001122", CancellationToken.None);
        Assert.Empty(archivedActiveOffers);

        var report = (await reportsService.GetCustomerActivityAsync(null, null, CancellationToken.None)).ToList();
        Assert.Single(report);
        Assert.Equal(1, report[0].GetType().GetProperty("PurchasesCount")!.GetValue(report[0]));
    }
}
