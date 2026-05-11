using System.Text.Json;
using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using TradingHallERP.Domain.Entities;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Concurrency;
using Microsoft.EntityFrameworkCore;
using Xunit;
using LoyaltyOffer = LoyaltyServer.Domain.Entities.Offer;
using ErpSaleItemDto = TradingHallERP.Application.Models.SaleItemDto;

namespace TradingHallTests.CrossModule.IntegrationTests;

public sealed class FullMvpScenarioIntegrationTests
{
    [Fact]
    public async Task End_to_end_sale_should_calculate_percent_offers_confirm_write_history_and_rollback()
    {
        var dbName = Guid.NewGuid().ToString();
        await using var loyaltyDb = TestContexts.CreateLoyaltyDb(dbName);
        await using var erpDb = TestContexts.CreateErpDb(dbName);
        await SeedTradingHallDataAsync(loyaltyDb, erpDb);

        var sms = new FakeLoyaltySmsService();
        var coordinator = new InMemoryRequestCoordinator();
        var loyaltyPublisher = new BridgeLoyaltyEventPublisher(erpDb, coordinator);
        var loyaltyWorkflow = new LoyaltyWorkflowService(loyaltyDb, loyaltyPublisher, sms, new InMemoryCustomerBalanceLock());
        var erpPublisher = new BridgeErpCommandPublisher(loyaltyWorkflow);
        var sales = new SalesWorkflowService(erpDb, erpPublisher, coordinator);

        var calculate = await sales.CalculateAsync(new CalculateReceiptRequest(
            "POS-01",
            "+79990001122",
            1000m,
            null,
            50m,
            "WS-01",
            new[]
            {
                new ErpSaleItemDto(1, 2m, 250m, 10),
                new ErpSaleItemDto(2, 1m, 500m, 20)
            }), TestContexts.CreateCashierPrincipal(), CancellationToken.None);

        Assert.Equal("Calculated", calculate.Status);
        Assert.Equal(825m, calculate.FinalAmount);
        Assert.Equal(125m, calculate.DiscountAmount);
        Assert.Equal(50m, calculate.SpentBonuses);
        Assert.Equal(25m, calculate.EarnedBonuses);
        Assert.Equal(200m, loyaltyDb.Customers.Single().BonusBalance);

        var confirm = await sales.ConfirmAsync(new ConfirmReceiptRequest(calculate.ReceiptId, "WS-01"), CancellationToken.None);

        Assert.Equal("Confirmed", confirm.Status);
        Assert.Equal("USERCOUPON", confirm.CouponPrint?.CouponCode);
        Assert.Equal(175m, loyaltyDb.Customers.Single().BonusBalance);
        Assert.Equal(2, loyaltyDb.BonusOperations.Count());
        Assert.Contains(loyaltyDb.BonusOperations, x => x.OperationType == "Redeem" && x.Amount == -50m);
        Assert.Contains(loyaltyDb.BonusOperations, x => x.OperationType == "Accrual" && x.Amount == 25m);

        var customerService = new CustomerService(loyaltyDb, sms, new InMemoryCustomerBalanceLock());
        var history = await customerService.GetHistoryAsync("+79990001122", CancellationToken.None);
        Assert.Equal(2, history.Count);

        var rollback = await sales.RollbackAsync(new RollbackReceiptRequest(calculate.ReceiptId, "WS-01", "Покупатель отказался"), CancellationToken.None);

        Assert.Equal("RolledBack", rollback.Status);
        Assert.Equal(200m, loyaltyDb.Customers.Single().BonusBalance);
        Assert.Equal(4, loyaltyDb.BonusOperations.Count());
        Assert.Contains(loyaltyDb.BonusOperations, x => x.OperationType == "RedeemRollback" && x.Amount == 50m);
        Assert.Contains(loyaltyDb.BonusOperations, x => x.OperationType == "AccrualRollback" && x.Amount == -25m);
        Assert.All(loyaltyDb.Offers.Where(x => x.Code != null), offer => Assert.False(offer.IsDeleted));
    }

    [Fact]
    public async Task Coupon_code_should_apply_default_offers_and_one_entered_coupon()
    {
        var dbName = Guid.NewGuid().ToString();
        await using var loyaltyDb = TestContexts.CreateLoyaltyDb(dbName);
        await using var erpDb = TestContexts.CreateErpDb(dbName);
        await SeedTradingHallDataAsync(loyaltyDb, erpDb);
        loyaltyDb.Offers.Add(new LoyaltyOffer
        {
            Id = 100,
            StatusType = "Active",
            Code = "PERSONAL100",
            OwnerCustomerId = 1,
            Name = "Личный купон 100",
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(10),
            DiscountType = "Fixed",
            DiscountValue = 100m,
            BonusAccrualType = "Fixed",
            BonusValue = 0m,
            Applicability = "AllReceipt",
            MinReceiptAmount = 0m,
            CreatedAt = DateTime.UtcNow
        });
        await loyaltyDb.SaveChangesAsync();

        var coordinator = new InMemoryRequestCoordinator();
        var loyaltyWorkflow = new LoyaltyWorkflowService(loyaltyDb, new BridgeLoyaltyEventPublisher(erpDb, coordinator), new FakeLoyaltySmsService(), new InMemoryCustomerBalanceLock());
        var sales = new SalesWorkflowService(erpDb, new BridgeErpCommandPublisher(loyaltyWorkflow), coordinator);

        var result = await sales.CalculateAsync(new CalculateReceiptRequest(
            "POS-01",
            "+79990001122",
            1000m,
            "PERSONAL100",
            0m,
            "WS-01",
            new[] { new ErpSaleItemDto(1, 2m, 250m, 10), new ErpSaleItemDto(2, 1m, 500m, 20) }), TestContexts.CreateCashierPrincipal(), CancellationToken.None);

        Assert.Equal(775m, result.FinalAmount);
        Assert.Equal(225m, result.DiscountAmount);
        Assert.Equal(new[] { 1, 2, 100 }, result.AppliedOfferIds.OrderBy(x => x).ToArray());
    }

    [Fact]
    public async Task Manager_flow_should_create_personal_offer_notify_client_adjust_balance_and_export_report()
    {
        var dbName = Guid.NewGuid().ToString();
        await using var loyaltyDb = TestContexts.CreateLoyaltyDb(dbName);
        await using var erpDb = TestContexts.CreateErpDb(dbName);
        await SeedTradingHallDataAsync(loyaltyDb, erpDb);
        var sms = new FakeLoyaltySmsService();

        var offerService = new OfferService(loyaltyDb, sms);
        var created = await offerService.CreateAsync(new LoyaltyServer.Application.Models.CreateOfferRequest(
            "Active",
            "VIP50",
            1,
            "Личный купон",
            "50 рублей",
            DateTime.UtcNow.AddDays(-1),
            DateTime.UtcNow.AddDays(3),
            "Fixed",
            50m,
            "Percent",
            1m,
            "AllReceipt",
            null,
            null,
            0m), "manager", "Manager", CancellationToken.None);

        Assert.Equal("VIP50", created.Code);
        Assert.Single(sms.Texts);
        Assert.Contains("VIP50", sms.Texts.Single().Text);

        var customerService = new CustomerService(loyaltyDb, sms, new InMemoryCustomerBalanceLock());
        await customerService.AdjustBalanceAsync(new LoyaltyServer.Application.Models.AdjustBalanceRequest("+79990001122", 20m, "Компенсация"), "manager", "Manager", CancellationToken.None);
        var history = await customerService.GetHistoryAsync("+79990001122", CancellationToken.None);
        Assert.Contains(history, x => x.OperationType == "ManualAccrual" && x.Amount == 20m);

        var report = new ReportsService(loyaltyDb);
        var csv = await report.ExportCustomerActivityCsvAsync(null, null, CancellationToken.None);
        Assert.Contains("Id;Имя;Телефон;Баланс бонусов", csv);
        Assert.Contains("+79990001122", csv);
    }

    [Fact]
    public async Task Client_login_flow_should_issue_client_role_and_mobile_data_should_match_phone()
    {
        await using var loyaltyDb = TestContexts.CreateLoyaltyDb(Guid.NewGuid().ToString());
        loyaltyDb.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", BonusBalance = 15m, CreatedAt = DateTime.UtcNow });
        await loyaltyDb.SaveChangesAsync();

        var sms = new FakeLoyaltySmsService();
        var auth = new LoyaltyServer.Application.Services.AuthService(loyaltyDb, new TestTokenService(), new FakeTradingHallERP(), new LoyaltyServer.Infrastructure.Security.Sha256PasswordHasher(), sms);
        await auth.RequestCustomerLoginCodeAsync(new LoyaltyServer.Application.Models.CustomerLoginRequest("+79990001122"), CancellationToken.None);
        var token = await auth.CustomerLoginByCodeAsync(new LoyaltyServer.Application.Models.ConfirmCustomerLoginRequest("+79990001122", sms.Codes.Single().Code), CancellationToken.None);

        Assert.Equal("Client", token.Role);
        Assert.True(loyaltyDb.SmsChallenges.Single().IsUsed);
        Assert.Contains(loyaltyDb.AuditLogs, x => x.Action == "LoginSucceeded" && x.PerformedRole == "Client");
    }

    private static async Task SeedTradingHallDataAsync(LoyaltyServer.Infrastructure.Persistence.LoyaltyDbContext loyaltyDb, TradingHallERP.Infrastructure.Persistence.ErpDbContext erpDb)
    {
        loyaltyDb.Customers.Add(new Customer { Id = 1, Phone = "+79990001122", Name = "Иван", BonusBalance = 200m, CreatedAt = DateTime.UtcNow });
        loyaltyDb.Offers.AddRange(
            new LoyaltyOffer
            {
                Id = 1,
                StatusType = "Active",
                Name = "10% на чек",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(10),
                DiscountType = "Percent",
                DiscountValue = 10m,
                BonusAccrualType = "Percent",
                BonusValue = 2m,
                Applicability = "AllReceipt",
                MinReceiptAmount = 0m,
                CreatedAt = DateTime.UtcNow
            },
            new LoyaltyOffer
            {
                Id = 2,
                StatusType = "Active",
                Name = "5% на категорию",
                StartDate = DateTime.UtcNow.AddDays(-1),
                EndDate = DateTime.UtcNow.AddDays(10),
                DiscountType = "Percent",
                DiscountValue = 5m,
                BonusAccrualType = "Fixed",
                BonusValue = 5m,
                Applicability = "Category",
                TargetCategoryId = 20,
                MinReceiptAmount = 0m,
                CreatedAt = DateTime.UtcNow
            },
            new LoyaltyOffer
            {
                Id = 3,
                StatusType = "Active",
                Code = "USERCOUPON",
                OwnerCustomerId = 1,
                Name = "Купон пользователя",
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

        erpDb.Categories.AddRange(new Category { Id = 10, Name = "Основная" }, new Category { Id = 20, Name = "Акционная" });
        erpDb.Products.AddRange(
            new Product { Id = 1, Name = "Товар 1", CategoryId = 10, Price = 250m },
            new Product { Id = 2, Name = "Товар 2", CategoryId = 20, Price = 500m });
        erpDb.Cashiers.Add(new TradingHallERP.Domain.Entities.Cashier { Id = 1, Login = "cashier", Name = "Кассир", PasswordHash = "hash", Role = "Cashier", CreatedAt = DateTime.UtcNow });
        erpDb.Workstations.Add(new Workstation { Id = 1, WorkstationCode = "WS-01", MachineName = "TEST", CashdeskAttached = true, LoyaltyAttached = true, LastSeenAt = DateTime.UtcNow, State = "Ready" });
        await erpDb.SaveChangesAsync();
    }

    private sealed class TestTokenService : LoyaltyServer.Application.Abstractions.ITokenService
    {
        public LoyaltyServer.Application.Models.TokenResponse CreateToken(Dictionary<string, string> claims, string role)
            => new("test-token", DateTime.UtcNow.AddHours(1), role);
    }
}
