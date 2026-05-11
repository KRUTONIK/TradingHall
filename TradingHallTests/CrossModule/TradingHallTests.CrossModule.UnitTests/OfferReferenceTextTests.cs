using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class OfferReferenceTextTests
{
    [Fact]
    public async Task Active_mobile_offers_should_contain_product_and_category_names()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990004455", Name = "Клиент", CreatedAt = DateTime.UtcNow });
        db.Offers.AddRange(
            new Offer
            {
                Id = 1,
                StatusType = "Active",
                Name = "Скидка на товар",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(5),
                DiscountType = "Fixed",
                DiscountValue = 100m,
                BonusAccrualType = "Fixed",
                BonusValue = 0m,
                Applicability = "Product",
                TargetProductId = 10,
                MinReceiptAmount = 0m,
                CreatedAt = DateTime.UtcNow
            },
            new Offer
            {
                Id = 2,
                StatusType = "Active",
                Name = "Бонусы за категорию",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(5),
                DiscountType = "Fixed",
                DiscountValue = 0m,
                BonusAccrualType = "Percent",
                BonusValue = 5m,
                Applicability = "Category",
                TargetCategoryId = 20,
                MinReceiptAmount = 0m,
                CreatedAt = DateTime.UtcNow
            });
        await db.SaveChangesAsync();

        var erp = new FakeTradingHallERP();
        erp.Products.Add(new ProductReferenceDto(10, "Кофе зерновой", 20, 699m));
        erp.Categories.Add(new CategoryReferenceDto(20, "Бакалея"));
        var service = new OfferService(db, new FakeLoyaltySmsService(), erp);

        var offers = (await service.GetActiveForCustomerAsync("+79990004455", CancellationToken.None)).OrderBy(x => x.Id).ToList();

        Assert.Equal("Кофе зерновой", offers[0].TargetProductName);
        Assert.Equal("Кофе зерновой", offers[0].TargetText);
        Assert.Equal("Бакалея", offers[1].TargetCategoryName);
        Assert.Equal("Бакалея", offers[1].TargetText);
    }

    [Fact]
    public async Task Catalog_should_keep_readable_fallback_when_erp_reference_is_missing()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Offers.Add(new Offer
        {
            Id = 3,
            StatusType = "Active",
            Name = "Скидка на неизвестный товар",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(5),
            DiscountType = "Fixed",
            DiscountValue = 50m,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = "Product",
            TargetProductId = 99,
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new OfferService(db, new FakeLoyaltySmsService(), new FakeTradingHallERP());

        var offer = (await service.GetCatalogAsync(CancellationToken.None)).Single();

        Assert.Null(offer.TargetProductName);
        Assert.Equal("Товар №99", offer.TargetText);
    }
}
