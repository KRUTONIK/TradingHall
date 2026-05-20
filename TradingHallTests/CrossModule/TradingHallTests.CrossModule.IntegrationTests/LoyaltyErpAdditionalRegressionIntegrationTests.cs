using TradingHallERP.Application.Common.Exceptions;
using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using TradingHallERP.Domain.Entities;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Concurrency;
using Xunit;

namespace TradingHallTests.CrossModule.IntegrationTests;

using ErpSaleItemDto = TradingHallERP.Application.Models.SaleItemDto;
using LoyaltyAdjustBalanceRequest = LoyaltyServer.Application.Models.AdjustBalanceRequest;
using LoyaltyCreateOfferRequest = LoyaltyServer.Application.Models.CreateOfferRequest;

public sealed class LoyaltyErpAdditionalRegressionIntegrationTests
{
    [Fact]
    public async Task End_to_end_coupon_confirm_should_archive_coupon_and_update_both_workflows()
    {
        var scenario = await CreateScenarioAsync();
        var (erpDb, loyaltyDb, salesService, _, _) = scenario;

        var calculated = await salesService.CalculateAsync(
            new CalculateReceiptRequest(
                "POS-01",
                "+79990003001",
                1000m,
                "VIP50",
                80m,
                "WS-REG-01",
                new[] { new ErpSaleItemDto(1, 4m, 100m), new ErpSaleItemDto(2, 6m, 100m) },
                "corr-reg-calc"),
            TestContexts.CreateCashierPrincipal(5),
            CancellationToken.None);

        Assert.Equal(740m, calculated.FinalAmount);
        Assert.Equal(180m, calculated.DiscountAmount);
        Assert.Equal(80m, calculated.SpentBonuses);
        Assert.Equal(16m, calculated.EarnedBonuses);

        var confirmed = await salesService.ConfirmAsync(new ConfirmReceiptRequest(calculated.ReceiptId, "WS-REG-01", "corr-reg-confirm"), CancellationToken.None);

        Assert.Equal("Confirmed", confirmed.Status);
        Assert.Equal(36m, loyaltyDb.Customers.Single(x => x.Phone == "+79990003001").BonusBalance);
        Assert.Equal("Archived", loyaltyDb.Offers.Single(x => x.Code == "VIP50").StatusType);
        Assert.Equal("Confirmed", loyaltyDb.PurchaseProcessingStates.Single(x => x.PurchaseId == calculated.ReceiptId).Status);
        Assert.Equal("Confirmed", erpDb.ReceiptWorkflowStates.Single(x => x.ReceiptId == calculated.ReceiptId).State);
        Assert.Equal("Confirmed", erpDb.Receipts.Single(x => x.Id == calculated.ReceiptId).Status);
    }

    [Fact]
    public async Task End_to_end_same_coupon_should_not_be_reusable_after_confirm()
    {
        var scenario = await CreateScenarioAsync();
        var (_, loyaltyDb, salesService, _, _) = scenario;

        var first = await salesService.CalculateAsync(
            new CalculateReceiptRequest("POS-01", "+79990003001", 500m, "VIP50", 0m, "WS-REG-01", new[] { new ErpSaleItemDto(1, 5m, 100m) }, "corr-first"),
            TestContexts.CreateCashierPrincipal(5),
            CancellationToken.None);
        await salesService.ConfirmAsync(new ConfirmReceiptRequest(first.ReceiptId, "WS-REG-01", "corr-first-confirm"), CancellationToken.None);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => salesService.CalculateAsync(
            new CalculateReceiptRequest("POS-01", "+79990003001", 500m, "VIP50", 0m, "WS-REG-01", new[] { new ErpSaleItemDto(1, 5m, 100m) }, "corr-second"),
            TestContexts.CreateCashierPrincipal(5),
            CancellationToken.None));

        Assert.Contains("coupon_not_applicable", ex.Message);
        Assert.Contains("не активен", ex.Message);
        Assert.Equal("Archived", loyaltyDb.Offers.Single(x => x.Code == "VIP50").StatusType);
    }

    [Fact]
    public async Task Manual_adjustment_then_sale_should_spend_adjusted_balance_and_write_full_history()
    {
        var scenario = await CreateScenarioAsync();
        var (_, loyaltyDb, salesService, customerService, _) = scenario;

        await customerService.AdjustBalanceAsync(new LoyaltyAdjustBalanceRequest("+79990003002", 75m, "Компенсация"), "manager", "Manager", CancellationToken.None);
        var calculated = await salesService.CalculateAsync(
            new CalculateReceiptRequest("POS-01", "+79990003002", 400m, null, 50m, "WS-REG-01", new[] { new ErpSaleItemDto(1, 4m, 100m) }, "corr-adjust-sale"),
            TestContexts.CreateCashierPrincipal(8),
            CancellationToken.None);
        await salesService.ConfirmAsync(new ConfirmReceiptRequest(calculated.ReceiptId, "WS-REG-01", "corr-adjust-confirm"), CancellationToken.None);

        Assert.Equal(35m, loyaltyDb.Customers.Single(x => x.Phone == "+79990003002").BonusBalance);
        var history = await customerService.GetHistoryAsync("+79990003002", CancellationToken.None);
        Assert.Contains(history, x => x.OperationType == "ManualAccrual" && x.Amount == 75m);
        Assert.Contains(history, x => x.OperationType == "Redeem" && x.Amount == -50m);
        Assert.Contains(history, x => x.OperationType == "Accrual" && x.Amount == 10m);
    }

    [Fact]
    public async Task Rollback_confirmed_purchase_should_restore_loyalty_balance_and_clear_erp_preview_fields()
    {
        var scenario = await CreateScenarioAsync();
        var (erpDb, loyaltyDb, salesService, _, _) = scenario;

        var calculated = await salesService.CalculateAsync(
            new CalculateReceiptRequest("POS-01", "+79990003001", 1000m, null, 80m, "WS-REG-01", new[] { new ErpSaleItemDto(1, 4m, 100m), new ErpSaleItemDto(2, 6m, 100m) }, "corr-rollback-calc"),
            TestContexts.CreateCashierPrincipal(5),
            CancellationToken.None);
        await salesService.ConfirmAsync(new ConfirmReceiptRequest(calculated.ReceiptId, "WS-REG-01", "corr-rollback-confirm"), CancellationToken.None);

        var rollback = await salesService.RollbackAsync(new RollbackReceiptRequest(calculated.ReceiptId, "WS-REG-01", "Возврат после оплаты", "corr-rollback"), CancellationToken.None);

        Assert.Equal("RolledBack", rollback.Status);
        Assert.Equal(100m, loyaltyDb.Customers.Single(x => x.Phone == "+79990003001").BonusBalance);
        Assert.True(loyaltyDb.Purchases.Single(x => x.Id == calculated.ReceiptId).IsDeleted);
        var erpReceipt = erpDb.Receipts.Single(x => x.Id == calculated.ReceiptId);
        Assert.Equal("RolledBack", erpReceipt.Status);
        Assert.Equal(erpReceipt.InitialAmount, erpReceipt.FinalAmount);
        Assert.Equal(0m, erpReceipt.RequestedBonuses);
        Assert.Null(erpReceipt.TerminalInfoJson);
        Assert.Null(erpReceipt.CouponPrintJson);
    }

    [Fact]
    public async Task Newly_created_personal_coupon_should_be_available_in_next_erp_calculation()
    {
        var scenario = await CreateScenarioAsync();
        var (_, _, salesService, customerService, offerService) = scenario;

        await offerService.CreateAsync(
            new LoyaltyCreateOfferRequest(
                "Active",
                "fresh25",
                null,
                "Свежий купон",
                "Минус 25",
                DateTime.UtcNow.AddMinutes(-1),
                DateTime.UtcNow.AddDays(2),
                "Fixed",
                25m,
                "Fixed",
                0m,
                "AllReceipt",
                null,
                null,
                26m) { OwnerCustomerPhone = "+79990003002" },
            "manager",
            "Manager",
            CancellationToken.None);

        var calculated = await salesService.CalculateAsync(
            new CalculateReceiptRequest("POS-01", "+79990003002", 400m, "FRESH25", 0m, "WS-REG-01", new[] { new ErpSaleItemDto(1, 4m, 100m) }, "corr-fresh"),
            TestContexts.CreateCashierPrincipal(8),
            CancellationToken.None);
        var customer = await customerService.GetByPhoneAsync("+79990003002", CancellationToken.None);

        Assert.Equal(335m, calculated.FinalAmount);
        Assert.Equal(65m, calculated.DiscountAmount);
        Assert.Equal(0m, customer.BonusBalance);
    }

    private static async Task<(TradingHallERP.Infrastructure.Persistence.ErpDbContext erpDb, LoyaltyServer.Infrastructure.Persistence.LoyaltyDbContext loyaltyDb, SalesWorkflowService salesService, CustomerService customerService, OfferService offerService)> CreateScenarioAsync()
    {
        var name = Guid.NewGuid().ToString();
        var erpDb = TestContexts.CreateErpDb(name);
        var loyaltyDb = TestContexts.CreateLoyaltyDb(name);

        erpDb.Categories.AddRange(
            new Category { Id = 10, Name = "Базовая", CreatedAt = DateTime.UtcNow },
            new Category { Id = 20, Name = "Премиум", CreatedAt = DateTime.UtcNow });
        erpDb.Products.AddRange(
            new Product { Id = 1, Name = "Молоко", CategoryId = 10, Price = 100m, CreatedAt = DateTime.UtcNow },
            new Product { Id = 2, Name = "Сыр", CategoryId = 20, Price = 100m, CreatedAt = DateTime.UtcNow });
        await erpDb.SaveChangesAsync();

        loyaltyDb.Customers.AddRange(
            new Customer { Id = 1, Phone = "+79990003001", Name = "Иван", BonusBalance = 100m, CreatedAt = DateTime.UtcNow },
            new Customer { Id = 2, Phone = "+79990003002", Name = "Анна", BonusBalance = 0m, CreatedAt = DateTime.UtcNow });
        loyaltyDb.Offers.AddRange(
            new Offer
            {
                Id = 1,
                StatusType = "Active",
                Name = "Общая 10%",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(10),
                DiscountType = "Percent",
                DiscountValue = 10m,
                BonusAccrualType = "Fixed",
                BonusValue = 10m,
                Applicability = "AllReceipt",
                MinReceiptAmount = 0m,
                CreatedAt = DateTime.UtcNow
            },
            new Offer
            {
                Id = 2,
                StatusType = "Active",
                Name = "Премиум 5%",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(10),
                DiscountType = "Percent",
                DiscountValue = 5m,
                BonusAccrualType = "Percent",
                BonusValue = 1m,
                Applicability = "Category",
                TargetCategoryId = 20,
                MinReceiptAmount = 0m,
                CreatedAt = DateTime.UtcNow
            },
            new Offer
            {
                Id = 3,
                StatusType = "Active",
                Code = "VIP50",
                OwnerCustomerId = 1,
                Name = "VIP купон",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(10),
                DiscountType = "Fixed",
                DiscountValue = 50m,
                BonusAccrualType = "Fixed",
                BonusValue = 0m,
                Applicability = "AllReceipt",
                MinReceiptAmount = 0m,
                CreatedAt = DateTime.UtcNow
            });
        await loyaltyDb.SaveChangesAsync();

        var requestCoordinator = new InMemoryRequestCoordinator();
        var sms = new FakeLoyaltySmsService();
        var loyaltyPublisher = new BridgeLoyaltyEventPublisher(erpDb, requestCoordinator);
        var loyaltyWorkflow = new LoyaltyWorkflowService(loyaltyDb, loyaltyPublisher, sms, new PostgresCustomerBalanceLock(loyaltyDb, new InProcessCustomerBalanceLockRegistry()));
        var erpPublisher = new BridgeErpCommandPublisher(loyaltyWorkflow);
        var workstationService = new WorkstationService(erpDb, new FakeQueueProvisioner());
        await workstationService.EnsureAsync(new TradingHallERP.Application.Models.EnsureWorkstationRequest("WS-REG-01", "PC-CASH", "cashdesk"), CancellationToken.None);
        await workstationService.EnsureAsync(new TradingHallERP.Application.Models.EnsureWorkstationRequest("WS-REG-01", "PC-LOYALTY", "loyalty-module"), CancellationToken.None);

        var salesService = new SalesWorkflowService(erpDb, erpPublisher, requestCoordinator);
        var customerService = new CustomerService(loyaltyDb, sms, new PostgresCustomerBalanceLock(loyaltyDb, new InProcessCustomerBalanceLockRegistry()));
        var offerService = new OfferService(loyaltyDb, sms);
        return (erpDb, loyaltyDb, salesService, customerService, offerService);
    }
}
