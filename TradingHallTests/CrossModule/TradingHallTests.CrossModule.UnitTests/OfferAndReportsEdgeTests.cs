using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class OfferAndReportsEdgeTests
{
    [Fact]
    public async Task GetActiveForCustomer_should_exclude_deleted_expired_and_foreign_offers()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.AddRange(
            new Customer { Id = 1, Phone = "+79990003001", Name = "Иван", CreatedAt = DateTime.UtcNow },
            new Customer { Id = 2, Phone = "+79990003002", Name = "Мария", CreatedAt = DateTime.UtcNow });
        db.Offers.AddRange(
            new Offer { Id = 1, StatusType = "Active", Name = "Общая", StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(1), DiscountType = "Percent", DiscountValue = 10, BonusAccrualType = "Fixed", BonusValue = 5, Applicability = "AllReceipt", CreatedAt = DateTime.UtcNow },
            new Offer { Id = 2, StatusType = "Active", Name = "Персональная", OwnerCustomerId = 1, StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(1), DiscountType = "Percent", DiscountValue = 5, BonusAccrualType = "Fixed", BonusValue = 2, Applicability = "AllReceipt", CreatedAt = DateTime.UtcNow },
            new Offer { Id = 3, StatusType = "Active", Name = "Чужая", OwnerCustomerId = 2, StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(1), DiscountType = "Percent", DiscountValue = 5, BonusAccrualType = "Fixed", BonusValue = 2, Applicability = "AllReceipt", CreatedAt = DateTime.UtcNow },
            new Offer { Id = 4, StatusType = "Active", Name = "Удаленная", StartDate = DateTime.UtcNow.AddDays(-1), EndDate = DateTime.UtcNow.AddDays(1), DiscountType = "Percent", DiscountValue = 5, BonusAccrualType = "Fixed", BonusValue = 2, Applicability = "AllReceipt", CreatedAt = DateTime.UtcNow, IsDeleted = true },
            new Offer { Id = 5, StatusType = "Active", Name = "Просроченная", StartDate = DateTime.UtcNow.AddDays(-10), EndDate = DateTime.UtcNow.AddDays(-5), DiscountType = "Percent", DiscountValue = 5, BonusAccrualType = "Fixed", BonusValue = 2, Applicability = "AllReceipt", CreatedAt = DateTime.UtcNow }
        );
        await db.SaveChangesAsync();

        var service = new OfferService(db, new FakeLoyaltySmsService());
        var result = (await service.GetActiveForCustomerAsync("+79990003001", CancellationToken.None)).ToList();

        Assert.Equal(2, result.Count);
        Assert.Contains(result, x => x.Id == 1);
        Assert.Contains(result, x => x.Id == 2);
        Assert.Equal("Archived", db.Offers.Single(x => x.Id == 5).StatusType);
    }

    [Fact]
    public async Task Archive_should_mark_offer_archived_and_write_audit()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Offers.Add(new Offer { Id = 11, StatusType = "Active", Name = "Акция", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddDays(2), DiscountType = "Percent", DiscountValue = 10, BonusAccrualType = "Fixed", BonusValue = 5, Applicability = "AllReceipt", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new OfferService(db, new FakeLoyaltySmsService());
        await service.ArchiveAsync(11, "manager", "Manager", CancellationToken.None);

        var offer = db.Offers.Single(x => x.Id == 11);
        Assert.False(offer.IsDeleted);
        Assert.Equal("Archived", offer.StatusType);
        Assert.Contains(db.AuditLogs, x => x.Action == "Archived" && x.EntityId == "11");
    }

    [Fact]
    public async Task Reports_should_ignore_deleted_entities_and_sort_by_purchase_count()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.AddRange(
            new Customer { Id = 1, Name = "Борис", Phone = "+79990003011", BonusBalance = 10m, CreatedAt = DateTime.UtcNow },
            new Customer { Id = 2, Name = "Анна", Phone = "+79990003012", BonusBalance = 20m, CreatedAt = DateTime.UtcNow },
            new Customer { Id = 3, Name = "Удалённый", Phone = "+79990003013", BonusBalance = 30m, CreatedAt = DateTime.UtcNow, IsDeleted = true });
        db.Purchases.AddRange(
            new Purchase { Id = 1, CustomerId = 1, CashierId = 1, SpentBonuses = 0, EarnedBonuses = 3, CreatedAt = DateTime.UtcNow },
            new Purchase { Id = 2, CustomerId = 2, CashierId = 1, SpentBonuses = 1, EarnedBonuses = 4, CreatedAt = DateTime.UtcNow },
            new Purchase { Id = 3, CustomerId = 2, CashierId = 1, SpentBonuses = 2, EarnedBonuses = 5, CreatedAt = DateTime.UtcNow },
            new Purchase { Id = 4, CustomerId = 2, CashierId = 1, SpentBonuses = 2, EarnedBonuses = 5, CreatedAt = DateTime.UtcNow, IsDeleted = true },
            new Purchase { Id = 5, CustomerId = 3, CashierId = 1, SpentBonuses = 9, EarnedBonuses = 9, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new ReportsService(db);
        var rows = (await service.GetCustomerActivityAsync(null, null, CancellationToken.None)).ToList();

        Assert.Equal(2, rows.Count);
        Assert.Equal("Анна", rows[0].GetType().GetProperty("Name")!.GetValue(rows[0]));
        Assert.Equal(2, rows[0].GetType().GetProperty("PurchasesCount")!.GetValue(rows[0]));
        Assert.Equal("Борис", rows[1].GetType().GetProperty("Name")!.GetValue(rows[1]));
    }
}
