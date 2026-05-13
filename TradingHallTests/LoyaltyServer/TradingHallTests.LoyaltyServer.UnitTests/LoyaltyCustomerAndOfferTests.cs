using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Concurrency;
using LoyaltyServer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace TradingHallTests.LoyaltyServerTests.UnitTests;

public sealed class LoyaltyCustomerAndOfferTests
{
    [Fact]
    public async Task CustomerService_ShouldRegisterCustomerAndWriteAuditAndSms()
    {
        await using var db = CreateDb();
        var sms = new FakeSmsService();
        var service = new CustomerService(db, sms, new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        var result = await service.RegisterAsync(
            new CustomerRegisterRequest("+79990001122", " Анна "), CancellationToken.None);

        Assert.Equal("Анна", result.Name);
        Assert.Equal(0m, result.BonusBalance);
        Assert.Single(db.AuditLogs);
        Assert.Single(sms.Texts);
    }

    [Fact]
    public async Task CustomerService_ShouldRejectDuplicatePhone()
    {
        await using var db = CreateDb();
        db.Customers.Add(new Customer { Phone = "+79990001122", Name = "Анна", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var service = new CustomerService(db, new FakeSmsService(), new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.RegisterAsync(new CustomerRegisterRequest("+79990001122", "Анна"), CancellationToken.None));
    }

    [Fact]
    public async Task OfferService_ShouldReturnReadableTargetTextForMobileDto()
    {
        await using var db = CreateDb();
        db.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Анна", CreatedAt = DateTime.UtcNow });
        db.Offers.Add(new Offer
        {
            Id = 10,
            StatusType = "Active",
            Code = "COFFEE100",
            Name = "Скидка на кофе",
            Description = "Персональное предложение",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(7),
            DiscountType = "Fixed",
            DiscountValue = 100m,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = "Product",
            TargetProductId = 5,
            MinReceiptAmount = 300m,
            OwnerCustomerId = 1,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        var erp = new FakeErpClient();
        erp.Products.Add(new ProductReferenceDto(5, "Кофе зерновой", 2, 599m));
        var service = new OfferService(db, new FakeSmsService(), erp);

        var offer = (await service.GetActiveForCustomerAsync("+79990001122", CancellationToken.None)).Single();

        Assert.Equal("Кофе зерновой", offer.TargetProductName);
        Assert.Equal("Кофе зерновой", offer.TargetText);
    }

    [Fact]
    public async Task DesktopGatewayService_ShouldForwardBearerTokenToErp()
    {
        var erp = new FakeErpClient();
        erp.Products.Add(new ProductReferenceDto(1, "Молоко", 10, 80m));
        var service = new DesktopGatewayService(erp);

        var products = await service.GetProductsAsync("jwt-token", CancellationToken.None);

        Assert.Single(products);
        Assert.Equal("jwt-token", erp.ForwardedTokens.Single());
    }

    private static LoyaltyDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<LoyaltyDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new LoyaltyDbContext(options);
    }


}
