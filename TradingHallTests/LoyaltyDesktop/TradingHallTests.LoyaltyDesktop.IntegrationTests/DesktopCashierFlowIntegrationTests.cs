using Xunit;
using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

public sealed class DesktopCashierFlowIntegrationTests
{
    [Fact]
    public async Task Cashier_flow_should_login_ensure_search_calculate_confirm_and_print_coupon()
    {
        var env = new DesktopFakeEnvironment();
        await env.Auth.LoginAsync("cashier", "cashier123", CancellationToken.None);

        var workstation = await env.PurchaseWorkflow.EnsureWorkstationAsync("WS-01", CancellationToken.None);
        var customer = await env.CustomerCards.SearchAsync("+79990001122", CancellationToken.None);
        var calc = await env.PurchaseWorkflow.CalculateAsync(new CalculatePurchaseRequestModel("POS-01", customer.Phone, 1000m, null, 50m, "WS-01", [new PurchaseItemInput(1, 2, 250m), new PurchaseItemInput(2, 1, 500m)]), CancellationToken.None);
        var confirm = await env.PurchaseWorkflow.ConfirmAsync(calc.ReceiptId, "WS-01", CancellationToken.None);

        Assert.True(workstation.IsReady);
        Assert.Equal("Иван Иванов", customer.Name);
        Assert.Equal(800m, calc.FinalAmount);
        Assert.Equal("Confirmed", confirm.Status);
        Assert.NotNull(confirm.CouponPrint);
    }

    [Fact]
    public async Task Cashier_flow_should_rollback_purchase()
    {
        var env = new DesktopFakeEnvironment();
        await env.Auth.LoginAsync("cashier", "cashier123", CancellationToken.None);

        var calc = await env.PurchaseWorkflow.CalculateAsync(new CalculatePurchaseRequestModel("POS-01", "+79990001122", 1000m, null, 0m, "WS-01", [new PurchaseItemInput(1, 1, 1000m)]), CancellationToken.None);
        var rollback = await env.PurchaseWorkflow.RollbackAsync(calc.ReceiptId, "WS-01", "Отмена кассиром", CancellationToken.None);

        Assert.Equal("RolledBack", rollback.Status);
        Assert.Contains("Отмена", rollback.Message);
    }
}
