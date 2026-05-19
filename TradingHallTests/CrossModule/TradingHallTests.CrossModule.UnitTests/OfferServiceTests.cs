using System.Net.Http;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class OfferServiceTests
{
    [Fact]
    public async Task Create_personal_offer_should_send_sms_notification()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer
        {
            Id = 1,
            Phone = "+79990000010",
            Name = "Покупатель",
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var sms = new FakeLoyaltySmsService();
        var service = new OfferService(db, sms);

        var offer = await service.CreateAsync(new CreateOfferRequest(
                "Active",
                "PERSONAL-1",
                1,
                "Персональная скидка",
                "Тест",
                DateTime.UtcNow.AddDays(-1),
                DateTime.UtcNow.AddDays(7),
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

        Assert.Equal("Персональная скидка", offer.Name);
        Assert.Single(sms.SentTexts);
        Assert.Contains(db.AuditLogs, x => x.Action == "Created");
    }

    [Fact]
    public async Task Update_should_modify_offer_and_notify_owner()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990000011", Name = "Клиент", CreatedAt = DateTime.UtcNow });
        db.Offers.Add(new Offer
        {
            Id = 10,
            StatusType = "Active",
            OwnerCustomerId = 1,
            Name = "Старая акция",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(7),
            DiscountType = "Fixed",
            DiscountValue = 10m,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = "AllReceipt",
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var sms = new FakeLoyaltySmsService();
        var service = new OfferService(db, sms);

        var updated = await service.UpdateAsync(10, new CreateOfferRequest(
            "Active",
            "UPD-1",
            1,
            "Новая акция",
            "Описание",
            DateTime.UtcNow.AddDays(-1),
            DateTime.UtcNow.AddDays(10),
            "Percent",
            15m,
            "Fixed",
            5m,
            "AllReceipt",
            null,
            null,
            200m), "manager", "Manager", CancellationToken.None);

        Assert.Equal("Новая акция", updated.Name);
        Assert.Equal("Percent", updated.DiscountType);
        Assert.Single(sms.SentTexts);
        Assert.Contains(db.AuditLogs, x => x.Action == "Updated");
    }

    [Fact]
    public async Task Archive_should_mark_offer_as_archived_without_hiding_from_catalog()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Offers.Add(new Offer
        {
            Id = 11,
            StatusType = "Active",
            Name = "Акция",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(1),
            DiscountType = "Fixed",
            DiscountValue = 10m,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = "AllReceipt",
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new OfferService(db, new FakeLoyaltySmsService());
        await service.ArchiveAsync(11, "manager", "Manager", CancellationToken.None);

        var entity = await db.Offers.SingleAsync(x => x.Id == 11);
        Assert.False(entity.IsDeleted);
        Assert.Equal("Archived", entity.StatusType);
        Assert.Contains(db.AuditLogs, x => x.Action == "Archived");
    }

    [Fact]
    public async Task GetActiveForCustomer_should_return_global_and_personal_offers_only()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.AddRange(
            new Customer { Id = 1, Phone = "+79990000012", Name = "Иван", CreatedAt = DateTime.UtcNow },
            new Customer { Id = 2, Phone = "+79990000013", Name = "Мария", CreatedAt = DateTime.UtcNow });
        db.Offers.AddRange(
            new Offer
            {
                Id = 1,
                StatusType = "Active",
                Name = "Общая",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(5),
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
                OwnerCustomerId = 1,
                Name = "Персональная Ивану",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(5),
                DiscountType = "Percent",
                DiscountValue = 5m,
                BonusAccrualType = "Fixed",
                BonusValue = 0m,
                Applicability = "AllReceipt",
                MinReceiptAmount = 0m,
                CreatedAt = DateTime.UtcNow
            },
            new Offer
            {
                Id = 3,
                StatusType = "Active",
                OwnerCustomerId = 2,
                Name = "Персональная Марии",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(5),
                DiscountType = "Percent",
                DiscountValue = 7m,
                BonusAccrualType = "Fixed",
                BonusValue = 0m,
                Applicability = "AllReceipt",
                MinReceiptAmount = 0m,
                CreatedAt = DateTime.UtcNow
            });
        await db.SaveChangesAsync();

        var service = new OfferService(db, new FakeLoyaltySmsService());
        var offers = await service.GetActiveForCustomerAsync("+79990000012", CancellationToken.None);

        Assert.Equal(2, offers.Count);
        Assert.Contains(offers, x => x.Name == "Общая");
        Assert.Contains(offers, x => x.Name == "Персональная Ивану");
        Assert.DoesNotContain(offers, x => x.Name == "Персональная Марии");
    }

    [Fact]
    public async Task Create_should_throw_when_dates_are_invalid()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var service = new OfferService(db, new FakeLoyaltySmsService());

        await Assert.ThrowsAsync<ValidationExceptionEx>(() => service.CreateAsync(
            new CreateOfferRequest(
                "Active",
                null,
                null,
                "Некорректная акция",
                "Описание",
                DateTime.UtcNow,
                DateTime.UtcNow.AddMinutes(-1),
                "Fixed",
                1m,
                "Fixed",
                0m,
                "AllReceipt",
                null,
                null,
                0m),
            "manager",
            "Manager",
            CancellationToken.None));
    }

    [Fact]
    public async Task Create_should_throw_clear_error_when_description_is_empty()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var service = new OfferService(db, new FakeLoyaltySmsService());

        var ex = await Assert.ThrowsAsync<ValidationExceptionEx>(() => service.CreateAsync(
            new CreateOfferRequest(
                "Active",
                null,
                null,
                "Акция без описания",
                "   ",
                DateTime.UtcNow.AddDays(-1),
                DateTime.UtcNow.AddDays(7),
                "Percent",
                10m,
                "Fixed",
                0m,
                "AllReceipt",
                null,
                null,
                100m),
            "manager",
            "Manager",
            CancellationToken.None));

        Assert.Contains("Описание", ex.Message);
    }

    [Fact]
    public async Task Create_should_save_offer_even_when_sms_notification_fails()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer
        {
            Id = 21,
            Phone = "+79990000021",
            Name = "Покупатель",
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new OfferService(db, new ThrowingLoyaltySmsService());

        var offer = await service.CreateAsync(new CreateOfferRequest(
                "Active",
                "FAIL-SMS-1",
                21,
                "Купон без SMS",
                "Купон должен сохраниться даже при сбое SMS-сервиса",
                DateTime.UtcNow.AddDays(-1),
                DateTime.UtcNow.AddDays(7),
                "Fixed",
                10m,
                "Fixed",
                0m,
                "AllReceipt",
                null,
                null,
                11m),
            "manager",
            "Manager",
            CancellationToken.None);

        Assert.Equal("FAIL-SMS-1", offer.Code);
        Assert.Contains(db.Offers, x => x.Code == "FAIL-SMS-1");
        Assert.Contains(db.AuditLogs, x => x.Action == "Created");
    }

    [Fact]
    public async Task Update_should_save_offer_even_when_sms_notification_fails()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        db.Customers.Add(new Customer { Id = 22, Phone = "+79990000022", Name = "Клиент", CreatedAt = DateTime.UtcNow });
        db.Offers.Add(new Offer
        {
            Id = 22,
            StatusType = "Active",
            Code = "OLD-SMS",
            OwnerCustomerId = 22,
            Name = "Старая акция",
            Description = "Старое описание",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(7),
            DiscountType = "Fixed",
            DiscountValue = 10m,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = "AllReceipt",
            MinReceiptAmount = 11m,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new OfferService(db, new ThrowingLoyaltySmsService());

        var updated = await service.UpdateAsync(22, new CreateOfferRequest(
            "Active",
            "NEW-SMS",
            22,
            "Новая акция",
            "Новое описание",
            DateTime.UtcNow.AddDays(-1),
            DateTime.UtcNow.AddDays(10),
            "Percent",
            15m,
            "Fixed",
            5m,
            "AllReceipt",
            null,
            null,
            100m), "manager", "Manager", CancellationToken.None);

        Assert.Equal("NEW-SMS", updated.Code);
        Assert.Equal("Новое описание", updated.Description);
        Assert.Contains(db.AuditLogs, x => x.Action == "Updated");
    }

    private sealed class ThrowingLoyaltySmsService : LoyaltyServer.Application.Abstractions.ILoyaltySmsService
    {
        public Task SendCodeAsync(string phone, string purpose, string code, CancellationToken cancellationToken)
            => throw new HttpRequestException("SMS service is unavailable.");

        public Task SendTextAsync(string phone, string type, string text, CancellationToken cancellationToken)
            => throw new HttpRequestException("SMS service is unavailable.");

        public Task<bool> PingAsync(CancellationToken cancellationToken) => Task.FromResult(false);
    }

}
