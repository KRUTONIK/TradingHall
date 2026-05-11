using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class WorkflowStatusAndManagerAccessTests
{
    [Fact]
    public void Manager_should_have_access_to_reports_offers_and_manual_operations()
    {
        var access = new RoleAccessService();
        Assert.True(access.CanOpenReportsTab("Manager"));
        Assert.True(access.CanOpenSettingsTab("Manager"));
        Assert.True(access.CanEditPersonalOffers("Manager"));
        Assert.True(access.CanExecuteManualOperations("Manager"));
    }

    [Fact]
    public void Cashier_should_not_have_access_to_manual_operations()
    {
        var access = new RoleAccessService();
        Assert.False(access.CanExecuteManualOperations("Cashier"));
    }

    [Fact]
    public async Task Purchase_workflow_service_should_return_receipt_status_from_erp()
    {
        var options = new DesktopClientOptions();
        var session = new SessionContext();
        session.Set(new SessionToken("token", DateTime.UtcNow.AddHours(1), "Manager", "manager"));
        var salesApi = new FakeSalesApiClient { ReceiptStatus = "Confirmed" };
        var service = new PurchaseWorkflowService(salesApi, new FakeReceiptPrinterAdapter(), options, session, new InputValidator());

        var receipt = await service.GetReceiptStatusAsync(101, CancellationToken.None);

        Assert.Equal(101, receipt.Id);
        Assert.Equal("Confirmed", receipt.Status);
    }
}
