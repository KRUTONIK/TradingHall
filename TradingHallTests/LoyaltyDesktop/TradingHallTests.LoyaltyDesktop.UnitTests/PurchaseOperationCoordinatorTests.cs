using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class PurchaseOperationCoordinatorTests
{
    [Fact]
    public void Operations_should_be_locked_until_purchase_and_customer_are_present()
    {
        var coordinator = new PurchaseOperationCoordinator();
        coordinator.SetWorkstationReady(true);

        Assert.False(coordinator.CanCalculate);

        coordinator.AttachPurchase(new PendingPurchaseModel(1001, "POS-01", "WS-01", 1000m, new[] { new PurchaseItemInput(1, 1, 100m) }, DateTime.UtcNow));
        Assert.False(coordinator.CanCalculate);

        coordinator.SelectCustomer(new CustomerCardModel(1, "+79990001122", "Иван Иванов", 500m));
        Assert.True(coordinator.CanCalculate);
    }

    [Fact]
    public void Reset_should_lock_purchase_operations_again()
    {
        var coordinator = new PurchaseOperationCoordinator();
        coordinator.SetWorkstationReady(true);
        coordinator.AttachPurchase(new PendingPurchaseModel(1001, "POS-01", "WS-01", 1000m, new[] { new PurchaseItemInput(1, 1, 100m) }, DateTime.UtcNow));
        coordinator.SelectCustomer(new CustomerCardModel(1, "+79990001122", "Иван Иванов", 500m));

        Assert.True(coordinator.CanCalculate);

        coordinator.ResetWorkflowState();

        Assert.False(coordinator.CanCalculate);
        Assert.True(coordinator.CanOpenHistory);
    }
}
