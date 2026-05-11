using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

public sealed class DesktopPurchaseInboxIntegrationTests
{
    [Fact]
    public async Task Purchase_from_queue_should_unlock_operations_only_after_customer_selected()
    {
        var env = new DesktopFakeEnvironment();
        await env.Auth.LoginAsync("cashier", "cashier123", CancellationToken.None);

        env.OperationCoordinator.SetWorkstationReady(true);
        env.PurchaseInbox.Publish(new PendingPurchaseModel(7001, "POS-01", "WS-01", 1000m, new[] { new PurchaseItemInput(1, 2, 250m), new PurchaseItemInput(2, 1, 500m) }, DateTime.UtcNow));
        env.OperationCoordinator.AttachPurchase(new PendingPurchaseModel(7001, "POS-01", "WS-01", 1000m, new[] { new PurchaseItemInput(1, 2, 250m), new PurchaseItemInput(2, 1, 500m) }, DateTime.UtcNow));

        Assert.False(env.OperationCoordinator.CanCalculate);

        var customer = await env.CustomerCards.SearchAsync("+79990001122", CancellationToken.None);
        env.OperationCoordinator.SelectCustomer(customer);

        Assert.True(env.OperationCoordinator.CanCalculate);
    }

    [Fact]
    public async Task Finalization_should_be_performed_by_cashdesk_workflow_service()
    {
        var env = new DesktopFakeEnvironment();
        await env.Auth.LoginAsync("manager", "manager123", CancellationToken.None);

        var calculated = await env.PurchaseWorkflow.CalculateAsync(
            new CalculatePurchaseRequestModel(
                "POS-01",
                "+79990001122",
                1000m,
                null,
                50m,
                "WS-01",
                new[] { new PurchaseItemInput(1, 2, 250m), new PurchaseItemInput(2, 1, 500m) }),
            CancellationToken.None);

        Assert.Equal("Calculated", calculated.Status);

        var result = await env.PurchaseWorkflow.ConfirmAsync(calculated.ReceiptId, "WS-01", CancellationToken.None);

        Assert.Equal("Confirmed", result.Status);
    }
}
