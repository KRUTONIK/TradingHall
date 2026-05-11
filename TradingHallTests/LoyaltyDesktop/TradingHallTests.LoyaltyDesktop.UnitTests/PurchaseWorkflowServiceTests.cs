using Xunit;
using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class PurchaseWorkflowServiceTests
{
    [Fact]
    public async Task Calculate_should_return_loyalty_result()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("t", DateTime.UtcNow.AddHours(1), "Cashier", "cashier"));
        var printer = new FakeReceiptPrinterAdapter();
        var service = new PurchaseWorkflowService(new FakeSalesApiClient(), printer, new DesktopClientOptions(), session, new InputValidator());

        var result = await service.CalculateAsync(new CalculatePurchaseRequestModel("POS-01", "+79990001122", 1000m, null, 50m, "WS-01", [new PurchaseItemInput(1, 2, 250m), new PurchaseItemInput(2, 1, 500m)]), CancellationToken.None);

        Assert.Equal(800m, result.FinalAmount);
        Assert.Equal(50m, result.SpentBonuses);
    }

    [Fact]
    public async Task Confirm_should_print_coupon_when_server_returns_coupon()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("t", DateTime.UtcNow.AddHours(1), "Cashier", "cashier"));
        var printer = new FakeReceiptPrinterAdapter();
        var service = new PurchaseWorkflowService(new FakeSalesApiClient(), printer, new DesktopClientOptions(), session, new InputValidator());

        var result = await service.ConfirmAsync(101, "WS-01", CancellationToken.None);

        Assert.Equal("Confirmed", result.Status);
        Assert.NotNull(printer.LastCoupon);
        Assert.Equal("NEXT100", printer.LastCoupon!.CouponCode);
    }

    [Fact]
    public async Task Rollback_should_return_operation_result()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("t", DateTime.UtcNow.AddHours(1), "Cashier", "cashier"));
        var service = new PurchaseWorkflowService(new FakeSalesApiClient(), new FakeReceiptPrinterAdapter(), new DesktopClientOptions(), session, new InputValidator());

        var result = await service.RollbackAsync(101, "WS-01", "Отмена", CancellationToken.None);

        Assert.Equal("RolledBack", result.Status);
        Assert.Contains("Отмена", result.Message);
    }

    [Fact]
    public async Task Ensure_workstation_should_return_ready_state()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("t", DateTime.UtcNow.AddHours(1), "Manager", "manager"));
        var service = new PurchaseWorkflowService(new FakeSalesApiClient(), new FakeReceiptPrinterAdapter(), new DesktopClientOptions(), session, new InputValidator());

        var result = await service.EnsureWorkstationAsync(CancellationToken.None);

        Assert.True(result.IsReady);
        Assert.Equal("WS-TEST-01", result.WorkstationCode);
    }

    [Fact]
    public async Task Cancel_purchase_should_delegate_to_rollback()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("t", DateTime.UtcNow.AddHours(1), "Cashier", "cashier"));
        var service = new PurchaseWorkflowService(new FakeSalesApiClient(), new FakeReceiptPrinterAdapter(), new DesktopClientOptions(), session, new InputValidator());

        var result = await service.CancelPurchaseAsync(777, "Оплата не прошла", CancellationToken.None);

        Assert.Equal("RolledBack", result.Status);
        Assert.Contains("Оплата не прошла", result.Message);
    }

}
