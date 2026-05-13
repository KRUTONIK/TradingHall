using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using TradingHallERP.Domain.Entities;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using Xunit;

namespace TradingHallTests.CrossModule.IntegrationTests;

using ErpSaleItemDto = TradingHallERP.Application.Models.SaleItemDto;
using ErpEnsureWorkstationRequest = TradingHallERP.Application.Models.EnsureWorkstationRequest;
using LoyaltySaleItemDto = LoyaltyServer.Application.Models.SaleItemDto;
using LoyaltyServer.Infrastructure.Concurrency;

public sealed class AdditionalWorkflowIntegrationTests
{
    private static async Task<(TradingHallERP.Infrastructure.Persistence.ErpDbContext erpDb, LoyaltyServer.Infrastructure.Persistence.LoyaltyDbContext loyaltyDb, SalesWorkflowService salesService, CustomerService customerService, OfferService offerService)> CreateScenarioAsync()
    {
        var erpDb = TestContexts.CreateErpDb(Guid.NewGuid().ToString());
        var loyaltyDb = TestContexts.CreateLoyaltyDb(Guid.NewGuid().ToString());

        erpDb.Categories.AddRange(
            new Category { Id = 1, Name = "Молочные", CreatedAt = DateTime.UtcNow },
            new Category { Id = 2, Name = "Выпечка", CreatedAt = DateTime.UtcNow });
        erpDb.Products.AddRange(
            new Product { Id = 1, Name = "Молоко", CategoryId = 1, Price = 95m, CreatedAt = DateTime.UtcNow },
            new Product { Id = 2, Name = "Сыр", CategoryId = 1, Price = 320m, CreatedAt = DateTime.UtcNow },
            new Product { Id = 4, Name = "Круассан", CategoryId = 2, Price = 120m, CreatedAt = DateTime.UtcNow });
        await erpDb.SaveChangesAsync();

        loyaltyDb.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван Иванов", BonusBalance = 500m, CreatedAt = DateTime.UtcNow });
        loyaltyDb.Offers.Add(new Offer
        {
            Id = 1,
            StatusType = "Active",
            Name = "Скидка 10%",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(30),
            DiscountType = "Percent",
            DiscountValue = 10m,
            BonusAccrualType = "Fixed",
            BonusValue = 20m,
            Applicability = "AllReceipt",
            MinReceiptAmount = 500m,
            CreatedAt = DateTime.UtcNow
        });
        await loyaltyDb.SaveChangesAsync();

        var requestCoordinator = new InMemoryRequestCoordinator();
        var sms = new FakeLoyaltySmsService();
        var loyaltyPublisher = new BridgeLoyaltyEventPublisher(erpDb, requestCoordinator);
        var loyaltyWorkflow = new LoyaltyWorkflowService(loyaltyDb, loyaltyPublisher, sms, new PostgresCustomerBalanceLock(loyaltyDb, new InProcessCustomerBalanceLockRegistry()));
        var erpPublisher = new BridgeErpCommandPublisher(loyaltyWorkflow);

        var workstationService = new WorkstationService(erpDb, new FakeQueueProvisioner());
        await workstationService.EnsureAsync(new ErpEnsureWorkstationRequest("WS-TEST-01", "PC-01", "cashdesk"), CancellationToken.None);
        await workstationService.EnsureAsync(new ErpEnsureWorkstationRequest("WS-TEST-01", "PC-01", "loyalty-module"), CancellationToken.None);

        var salesService = new SalesWorkflowService(erpDb, erpPublisher, requestCoordinator);
        var customerService = new CustomerService(loyaltyDb, sms, new PostgresCustomerBalanceLock(loyaltyDb, new InProcessCustomerBalanceLockRegistry()));
        var offerService = new OfferService(loyaltyDb, sms);
        return (erpDb, loyaltyDb, salesService, customerService, offerService);
    }

    [Fact]
    public async Task Declined_sale_should_not_change_customer_balance_or_history()
    {
        var (_, _, salesService, customerService, _) = await CreateScenarioAsync();
        var cashier = TestContexts.CreateCashierPrincipal(role: "Manager", login: "manager");

        var before = await customerService.GetByPhoneAsync("+79990001122", CancellationToken.None);

        var calculation = await salesService.CalculateAsync(
            new CalculateReceiptRequest(
                "WS-TEST-01",
                "+79990001122",
                990m,
                null,
                150m,
                "WS-TEST-01",
                new[]
                {
                    new ErpSaleItemDto(1, 2, 95m),
                    new ErpSaleItemDto(2, 1, 320m),
                    new ErpSaleItemDto(4, 4, 120m)
                }),
            cashier,
            CancellationToken.None);

        var rollback = await salesService.RollbackAsync(new RollbackReceiptRequest(calculation.ReceiptId, "WS-TEST-01", "Отмена"), CancellationToken.None);
        var after = await customerService.GetByPhoneAsync("+79990001122", CancellationToken.None);
        var history = await customerService.GetHistoryAsync("+79990001122", CancellationToken.None);

        Assert.Equal("RolledBack", rollback.Status);
        Assert.Equal(before.BonusBalance, after.BonusBalance);
        Assert.Empty(history);
    }

    [Fact]
    public async Task Offer_catalog_should_include_active_and_archived_items()
    {
        var (_, _, _, _, offerService) = await CreateScenarioAsync();

        var created = await offerService.CreateAsync(
            new CreateOfferRequest(
                "Active",
                null,
                null,
                "Весенняя скидка",
                "Описание",
                DateTime.UtcNow.AddDays(-1),
                DateTime.UtcNow.AddDays(10),
                "Fixed",
                100m,
                "Fixed",
                0m,
                "AllReceipt",
                null,
                null,
                1000m),
            "manager",
            "Manager",
            CancellationToken.None);

        await offerService.ArchiveAsync(created.Id, "manager", "Manager", CancellationToken.None);

        var catalog = await offerService.GetCatalogAsync(CancellationToken.None);

        Assert.Contains(catalog, x => x.Id == created.Id && x.StatusType == "Archived");
        Assert.Contains(catalog, x => x.StatusType == "Active");
    }
}
