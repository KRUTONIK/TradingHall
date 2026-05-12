using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using Xunit;
using LoyaltyServer.Infrastructure.Concurrency;

namespace TradingHallTests.CrossModule.IntegrationTests;

public sealed class AuditTrailIntegrationTests
{
    [Fact]
    public async Task Cross_cutting_audit_should_be_written_for_key_customer_and_admin_operations()
    {
        await using var db = TestContexts.CreateLoyaltyDb(Guid.NewGuid().ToString());
        var sms = new FakeLoyaltySmsService();
        var customerService = new CustomerService(db, sms, new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry()));
        var offerService = new OfferService(db, sms);

        var customer = await customerService.RegisterAsync(new CustomerRegisterRequest("+79995550000", "Елена"), CancellationToken.None);
        await customerService.AdjustBalanceAsync(new AdjustBalanceRequest(customer.Phone, 20m, "Бонус"), "manager", "Manager", CancellationToken.None);

        var offer = await offerService.CreateAsync(new CreateOfferRequest(
            "Active",
            "AUDIT-1",
            customer.Id,
            "Акция",
            "Описание",
            DateTime.UtcNow.AddDays(-1),
            DateTime.UtcNow.AddDays(10),
            "Fixed",
            50m,
            "Fixed",
            0m,
            "AllReceipt",
            null,
            null,
            100m), "manager", "Manager", CancellationToken.None);

        await offerService.ArchiveAsync(offer.Id, "manager", "Manager", CancellationToken.None);

        var actions = db.AuditLogs.Select(x => x.Action).ToList();
        Assert.Contains("Registered", actions);
        Assert.Contains("BalanceAdjusted", actions);
        Assert.Contains("Created", actions);
        Assert.Contains("Archived", actions);
    }
}
