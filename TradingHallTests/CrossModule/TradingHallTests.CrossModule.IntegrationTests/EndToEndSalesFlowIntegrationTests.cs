using TradingHallERP.Application.Common.Exceptions;
using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using TradingHallERP.Domain.Entities;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using Xunit;
using LoyaltyServer.Infrastructure.Concurrency;

namespace TradingHallTests.CrossModule.IntegrationTests;

public sealed class EndToEndSalesFlowIntegrationTests
{
    private static async Task<(TradingHallERP.Infrastructure.Persistence.ErpDbContext erpDb, LoyaltyServer.Infrastructure.Persistence.LoyaltyDbContext loyaltyDb, SalesWorkflowService salesService, FakeLoyaltySmsService sms)>
        CreateScenarioAsync()
    {
        var erpDb = TestContexts.CreateErpDb(Guid.NewGuid().ToString());
        var loyaltyDb = TestContexts.CreateLoyaltyDb(Guid.NewGuid().ToString());

        var dairy = new Category { Id = 1, Name = "Молочные", CreatedAt = DateTime.UtcNow };
        var bakery = new Category { Id = 2, Name = "Выпечка", CreatedAt = DateTime.UtcNow };
        erpDb.Categories.AddRange(dairy, bakery);
        erpDb.Products.AddRange(
            new Product { Id = 1, Name = "Молоко", CategoryId = 1, Price = 95m, CreatedAt = DateTime.UtcNow },
            new Product { Id = 2, Name = "Сыр", CategoryId = 1, Price = 320m, CreatedAt = DateTime.UtcNow },
            new Product { Id = 4, Name = "Круассан", CategoryId = 2, Price = 120m, CreatedAt = DateTime.UtcNow });
        await erpDb.SaveChangesAsync();

        loyaltyDb.Customers.Add(new Customer
        {
            Id = 1,
            Phone = "+79990001122",
            Name = "Иван Иванов",
            BonusBalance = 500m,
            CreatedAt = DateTime.UtcNow
        });
        loyaltyDb.Offers.AddRange(
            new Offer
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
            },
            new Offer
            {
                Id = 2,
                StatusType = "Active",
                OwnerCustomerId = 1,
                Name = "Персональная 5%",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(30),
                DiscountType = "Percent",
                DiscountValue = 5m,
                BonusAccrualType = "Fixed",
                BonusValue = 5m,
                Applicability = "AllReceipt",
                MinReceiptAmount = 300m,
                CreatedAt = DateTime.UtcNow
            },
            new Offer
            {
                Id = 3,
                StatusType = "Active",
                Code = "FIX100",
                OwnerCustomerId = 1,
                Name = "Купон 100",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(30),
                DiscountType = "Fixed",
                DiscountValue = 100m,
                BonusAccrualType = "Fixed",
                BonusValue = 0m,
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
        await workstationService.EnsureAsync(new EnsureWorkstationRequest("WS-TEST-01", "PC-01", "cashdesk"), CancellationToken.None);
        await workstationService.EnsureAsync(new EnsureWorkstationRequest("WS-TEST-01", "PC-01", "loyalty-module"), CancellationToken.None);

        var salesService = new SalesWorkflowService(erpDb, erpPublisher, requestCoordinator);
        return (erpDb, loyaltyDb, salesService, sms);
    }

    [Fact]
    public async Task Calculate_confirm_and_rollback_should_work_across_erp_and_loyalty()
    {
        var scenario = await CreateScenarioAsync();
        var (erpDb, loyaltyDb, salesService, sms) = scenario;
        var cashier = TestContexts.CreateCashierPrincipal();

        var calculated = await salesService.CalculateAsync(
            new CalculateReceiptRequest(
                "POS-01",
                "+79990001122",
                1000m,
                null,
                50m,
                "WS-TEST-01",
                new[]
                {
                    new SaleItemDto(1, 2, 250m),
                    new SaleItemDto(2, 1, 300m),
                    new SaleItemDto(4, 1, 200m)
                }),
            cashier,
            CancellationToken.None);

        Assert.Equal(800m, calculated.FinalAmount);
        Assert.Equal(50m, calculated.SpentBonuses);
        Assert.Equal(25m, calculated.EarnedBonuses);
        Assert.NotNull(calculated.TerminalInfo);

        var confirmed = await salesService.ConfirmAsync(new ConfirmReceiptRequest(calculated.ReceiptId, "WS-TEST-01"), CancellationToken.None);
        Assert.Equal("Confirmed", confirmed.Status);
        Assert.Equal(475m, loyaltyDb.Customers.Single(x => x.Id == 1).BonusBalance);
        Assert.NotNull(confirmed.CouponPrint);
        Assert.Equal("FIX100", confirmed.CouponPrint!.CouponCode);
        Assert.Empty(sms.Texts);

        var calculated2 = await salesService.CalculateAsync(
            new CalculateReceiptRequest(
                "POS-01",
                "+79990001122",
                500m,
                null,
                0m,
                "WS-TEST-01",
                new[] { new SaleItemDto(1, 1, 500m) }),
            cashier,
            CancellationToken.None);

        var rolledBack = await salesService.RollbackAsync(new RollbackReceiptRequest(calculated2.ReceiptId, "WS-TEST-01", "Отмена"), CancellationToken.None);
        Assert.Equal("RolledBack", rolledBack.Status);
        Assert.Equal("RolledBack", erpDb.ReceiptWorkflowStates.Single(x => x.ReceiptId == calculated2.ReceiptId).State);
    }

    [Fact]
    public async Task Calculate_with_coupon_code_should_apply_default_offers_and_one_coupon()
    {
        var scenario = await CreateScenarioAsync();
        var (_, _, salesService, _) = scenario;
        var cashier = TestContexts.CreateCashierPrincipal();

        var calculated = await salesService.CalculateAsync(
            new CalculateReceiptRequest(
                "POS-01",
                "+79990001122",
                1000m,
                "FIX100",
                0m,
                "WS-TEST-01",
                new[] { new SaleItemDto(1, 1, 1000m) }),
            cashier,
            CancellationToken.None);

        Assert.Equal(750m, calculated.FinalAmount);
        Assert.Equal(new[] { 1, 2, 3 }, calculated.AppliedOfferIds.OrderBy(x => x).ToArray());
    }


    [Fact]
    public async Task GetReceipt_should_return_dto_without_recursive_graph_and_rollback_should_clear_preview_fields()
    {
        var scenario = await CreateScenarioAsync();
        var (erpDb, _, salesService, _) = scenario;
        var cashier = TestContexts.CreateCashierPrincipal();

        var calculated = await salesService.CalculateAsync(
            new CalculateReceiptRequest(
                "POS-01",
                "+79990001122",
                990m,
                null,
                150m,
                "WS-TEST-01",
                new[] { new SaleItemDto(1, 2, 250m), new SaleItemDto(2, 1, 290m), new SaleItemDto(4, 1, 200m) }),
            cashier,
            CancellationToken.None);

        var rolled = await salesService.RollbackAsync(new RollbackReceiptRequest(calculated.ReceiptId, "WS-TEST-01", "Отмена"), CancellationToken.None);
        Assert.Equal("RolledBack", rolled.Status);

        var receipt = await salesService.GetReceiptAsync(calculated.ReceiptId, CancellationToken.None);
        Assert.NotNull(receipt);
        Assert.Equal("RolledBack", receipt!.Status);
        Assert.Null(receipt.TerminalInfoJson);
        Assert.Null(receipt.CouponPrintJson);
        Assert.Equal(receipt.InitialAmount, receipt.FinalAmount);
        Assert.All(receipt.Items, item => Assert.True(item.ProductId > 0));
    }

    [Fact]
    public async Task Calculate_should_fail_across_erp_and_loyalty_when_customer_missing()
    {
        var scenario = await CreateScenarioAsync();
        var (_, _, salesService, _) = scenario;
        var cashier = TestContexts.CreateCashierPrincipal();

        await Assert.ThrowsAsync<InvalidOperationException>(() => salesService.CalculateAsync(
            new CalculateReceiptRequest(
                "POS-01",
                "+70000000000",
                500m,
                null,
                0m,
                "WS-TEST-01",
                new[] { new SaleItemDto(1, 1, 500m) }),
            cashier,
            CancellationToken.None));
    }

    [Fact]
    public async Task Calculate_should_fail_when_workstation_not_ready()
    {
        await using var erpDb = TestContexts.CreateErpDb(Guid.NewGuid().ToString());
        await using var loyaltyDb = TestContexts.CreateLoyaltyDb(Guid.NewGuid().ToString());
        erpDb.Products.Add(new Product { Id = 1, Name = "Молоко", CategoryId = 1, Price = 95m, CreatedAt = DateTime.UtcNow });
        await erpDb.SaveChangesAsync();

        loyaltyDb.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", BonusBalance = 10m, CreatedAt = DateTime.UtcNow });
        await loyaltyDb.SaveChangesAsync();

        var requestCoordinator = new InMemoryRequestCoordinator();
        var loyaltyWorkflow = new LoyaltyWorkflowService(loyaltyDb, new BridgeLoyaltyEventPublisher(erpDb, requestCoordinator), new FakeLoyaltySmsService(), new PostgresCustomerBalanceLock(loyaltyDb, new InProcessCustomerBalanceLockRegistry()));
        var salesService = new SalesWorkflowService(erpDb, new BridgeErpCommandPublisher(loyaltyWorkflow), requestCoordinator);

        await Assert.ThrowsAsync<ConflictException>(() => salesService.CalculateAsync(
            new CalculateReceiptRequest("POS-01", "+79990001122", 95m, null, 0m, "WS-TEST-01", new[] { new SaleItemDto(1, 1, 95m) }),
            TestContexts.CreateCashierPrincipal(),
            CancellationToken.None));
    }
}
