using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using Xunit;
using LoyaltyServer.Infrastructure.Concurrency;

namespace TradingHallTests.CrossModule.IntegrationTests;

public sealed class CustomerReadFlowIntegrationTests
{
    [Fact]
    public async Task Customer_read_use_cases_should_cover_profile_history_active_offers_and_terminal()
    {
        await using var db = TestContexts.CreateLoyaltyDb(Guid.NewGuid().ToString());
        db.Customers.Add(new Customer
        {
            Id = 1,
            Phone = "+79990002222",
            Name = "Ольга",
            BonusBalance = 120m,
            CreatedAt = DateTime.UtcNow
        });
        db.Purchases.AddRange(
            new Purchase { Id = 10, CustomerId = 1, CashierId = 1, EarnedBonuses = 10m, SpentBonuses = 5m, CreatedAt = DateTime.UtcNow.AddMinutes(-5) },
            new Purchase { Id = 11, CustomerId = 1, CashierId = 1, EarnedBonuses = 20m, SpentBonuses = 0m, CreatedAt = DateTime.UtcNow });
        db.PurchaseProcessingStates.AddRange(
            new PurchaseProcessingState { PurchaseId = 10, Status = "Confirmed", CorrelationId = "r1", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow.AddMinutes(-5) },
            new PurchaseProcessingState { PurchaseId = 11, Status = "Confirmed", CorrelationId = "r2", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        db.Offers.AddRange(
            new Offer
            {
                Id = 1,
                StatusType = "Active",
                Name = "Общая акция",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(10),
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
                Name = "Персональная акция",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(10),
                DiscountType = "Fixed",
                DiscountValue = 100m,
                BonusAccrualType = "Fixed",
                BonusValue = 0m,
                Applicability = "AllReceipt",
                MinReceiptAmount = 500m,
                CreatedAt = DateTime.UtcNow
            });
        await db.SaveChangesAsync();

        var sms = new FakeLoyaltySmsService();
        var customerService = new CustomerService(db, sms, new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        var offerService = new OfferService(db, sms);
        var terminalService = new TerminalService(db);

        var customer = await customerService.GetByPhoneAsync("+79990002222", CancellationToken.None);
        var history = (await customerService.GetHistoryAsync("+79990002222", CancellationToken.None)).ToList();
        var offers = await offerService.GetActiveForCustomerAsync("+79990002222", CancellationToken.None);
        var terminal = await terminalService.GetTerminalInfoAsync("+79990002222", CancellationToken.None);

        Assert.Equal("Ольга", customer.Name);
        Assert.Equal(3, history.Count);
        Assert.Equal(2, offers.Count);
        Assert.Equal(120m, terminal.BonusBalance);
        Assert.Equal("+79990002222", terminal.CustomerPhone);
    }
}
