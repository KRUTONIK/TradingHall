using TradingHallERP.Application.Common.Exceptions;
using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using TradingHallERP.Domain.Entities;
using TradingHallERP.Infrastructure.Security;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class ErpAuthAndSalesWorkflowTests
{
    [Fact]
    public async Task ErpAuth_should_return_cashier_for_valid_credentials()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        var hasher = new Sha256PasswordHasher();
        db.Cashiers.Add(new Cashier
        {
            Id = 1,
            Login = "cashier",
            Name = "Кассир",
            Role = "Cashier",
            PasswordHash = hasher.Hash("cashier123"),
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new AuthService(db, hasher);
        var result = await service.LoginAsync(new CashierLoginRequest("cashier", "cashier123"), CancellationToken.None);

        Assert.Equal(1, result.CashierId);
        Assert.Equal("Cashier", result.Role);
    }

    [Fact]
    public async Task ErpAuth_should_throw_for_invalid_credentials()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        var hasher = new Sha256PasswordHasher();
        db.Cashiers.Add(new Cashier
        {
            Id = 1,
            Login = "cashier",
            Name = "Кассир",
            Role = "Cashier",
            PasswordHash = hasher.Hash("cashier123"),
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new AuthService(db, hasher);
        var ex = await Assert.ThrowsAsync<UnauthorizedExceptionEx>(() =>
            service.LoginAsync(new CashierLoginRequest("cashier", "wrong"), CancellationToken.None));

        Assert.Equal("invalid_credentials", ex.Code);
    }

    [Fact]
    public async Task Sales_calculate_should_throw_when_workstation_not_ready()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Products.Add(new Product { Id = 1, Name = "Товар", CategoryId = 1, Price = 10m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new SalesWorkflowService(db, new FakeErpMessagePublisher(), new ImmediateRequestCoordinator(new CalculateReceiptResult(1, "Calculated", 10m, 0m, 0m, 0m, null, null, Array.Empty<int>())));

        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.CalculateAsync(
            new CalculateReceiptRequest("POS-01", "+7999", 10m, null, 0m, "WS-NOT-READY", new[] { new TradingHallERP.Application.Models.SaleItemDto(1, 1, 10m) }),
            UnitTestContexts.CreateCashierPrincipal(),
            CancellationToken.None));

        Assert.Equal("workstation_not_ready", ex.Code);
    }

    [Fact]
    public async Task Sales_calculate_should_throw_when_product_not_found()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Workstations.Add(new Workstation
        {
            WorkstationCode = "WS-01",
            MachineName = "PC-01",
            CashdeskAttached = true,
            LoyaltyAttached = true,
            State = "Ready",
            LastSeenAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new SalesWorkflowService(db, new FakeErpMessagePublisher(), new ImmediateRequestCoordinator(new CalculateReceiptResult(1, "Calculated", 10m, 0m, 0m, 0m, null, null, Array.Empty<int>())));

        await Assert.ThrowsAsync<ValidationExceptionEx>(() => service.CalculateAsync(
            new CalculateReceiptRequest("POS-01", "+7999", 10m, null, 0m, "WS-01", new[] { new TradingHallERP.Application.Models.SaleItemDto(999, 1, 10m) }),
            UnitTestContexts.CreateCashierPrincipal(),
            CancellationToken.None));
    }

    [Fact]
    public async Task Sales_calculate_should_throw_when_cashier_claim_missing()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Products.Add(new Product { Id = 1, Name = "Товар", CategoryId = 1, Price = 10m, CreatedAt = DateTime.UtcNow });
        db.Workstations.Add(new Workstation
        {
            WorkstationCode = "WS-01",
            MachineName = "PC-01",
            CashdeskAttached = true,
            LoyaltyAttached = true,
            State = "Ready",
            LastSeenAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new SalesWorkflowService(db, new FakeErpMessagePublisher(), new ImmediateRequestCoordinator(new CalculateReceiptResult(1, "Calculated", 10m, 0m, 0m, 0m, null, null, Array.Empty<int>())));

        var ex = await Assert.ThrowsAsync<UnauthorizedExceptionEx>(() => service.CalculateAsync(
            new CalculateReceiptRequest("POS-01", "+7999", 10m, null, 0m, "WS-01", new[] { new TradingHallERP.Application.Models.SaleItemDto(1, 1, 10m) }),
            UnitTestContexts.CreateAnonymousPrincipal(),
            CancellationToken.None));

        Assert.Equal("cashier_claim_missing", ex.Code);
    }

    [Fact]
    public async Task Sales_calculate_should_validate_empty_items_and_negative_requested_bonuses()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        var service = new SalesWorkflowService(db, new FakeErpMessagePublisher(), new ImmediateRequestCoordinator(new CalculateReceiptResult(1, "Calculated", 10m, 0m, 0m, 0m, null, null, Array.Empty<int>())));

        await Assert.ThrowsAsync<ValidationExceptionEx>(() => service.CalculateAsync(
            new CalculateReceiptRequest("POS-01", "+7999", 10m, null, 0m, "WS-01", Array.Empty<TradingHallERP.Application.Models.SaleItemDto>()),
            UnitTestContexts.CreateCashierPrincipal(),
            CancellationToken.None));

        await Assert.ThrowsAsync<ValidationExceptionEx>(() => service.CalculateAsync(
            new CalculateReceiptRequest("POS-01", "+7999", 10m, null, -1m, "WS-01", new[] { new TradingHallERP.Application.Models.SaleItemDto(1, 1, 10m) }),
            UnitTestContexts.CreateCashierPrincipal(),
            CancellationToken.None));
    }

    [Fact]
    public async Task Sales_confirm_and_rollback_should_throw_when_receipt_not_found()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        var service = new SalesWorkflowService(db, new FakeErpMessagePublisher(), new ImmediateRequestCoordinator(new WorkflowResult(1, "Confirmed", "ok")));

        await Assert.ThrowsAsync<NotFoundException>(() => service.ConfirmAsync(new ConfirmReceiptRequest(1, "WS-01"), CancellationToken.None));
        await Assert.ThrowsAsync<NotFoundException>(() => service.RollbackAsync(new RollbackReceiptRequest(1, "WS-01", "Отмена"), CancellationToken.None));
    }

    [Fact]
    public async Task Sales_calculate_should_mark_timeout_state_when_loyalty_does_not_reply()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Products.Add(new Product { Id = 1, Name = "Товар", CategoryId = 1, Price = 10m, CreatedAt = DateTime.UtcNow });
        db.Workstations.Add(new Workstation
        {
            WorkstationCode = "WS-01",
            MachineName = "PC-01",
            CashdeskAttached = true,
            LoyaltyAttached = true,
            State = "Ready",
            LastSeenAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new SalesWorkflowService(db, new FakeErpMessagePublisher(), new TimeoutRequestCoordinator());

        var ex = await Assert.ThrowsAsync<IntegrationException>(() => service.CalculateAsync(
            new CalculateReceiptRequest("POS-01", "+7999", 10m, null, 0m, "WS-01", new[] { new TradingHallERP.Application.Models.SaleItemDto(1, 1, 10m) }),
            UnitTestContexts.CreateCashierPrincipal(),
            CancellationToken.None));

        Assert.Equal("loyalty_timeout", ex.Code);
        Assert.Equal("LoyaltyTimeout", db.Receipts.Single().Status);
        Assert.Equal("LoyaltyTimeout", db.ReceiptWorkflowStates.Single().State);
    }
}
