using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class RoleAccessServiceTests
{
    [Theory]
    [InlineData("Cashier", true, false, false)]
    [InlineData("Manager", true, true, true)]
    [InlineData("Client", false, false, false)]
    public void Role_rights_should_match_expected(string role, bool work, bool settings, bool reports)
    {
        var service = new RoleAccessService();
        Assert.Equal(work, service.CanOpenWorkTab(role));
        Assert.Equal(work, service.CanOpenCustomerOperationsTab(role));
        Assert.Equal(settings, service.CanOpenSettingsTab(role));
        Assert.Equal(reports, service.CanOpenReportsTab(role));
        Assert.Equal(settings, service.CanEditPersonalOffers(role));
    }

    [Fact]
    public void Cashier_should_not_access_manager_only_tabs()
    {
        var service = new RoleAccessService();
        Assert.False(service.CanOpenReportsTab("Cashier"));
        Assert.False(service.CanOpenSettingsTab("Cashier"));
        Assert.False(service.CanExecuteManualOperations("Cashier"));
    }

    [Fact]
    public void Manager_should_access_extended_features()
    {
        var service = new RoleAccessService();
        Assert.True(service.CanOpenWorkTab("Manager"));
        Assert.True(service.CanOpenCustomerOperationsTab("Manager"));
        Assert.True(service.CanOpenReportsTab("Manager"));
        Assert.True(service.CanOpenSettingsTab("Manager"));
        Assert.True(service.CanExecuteManualOperations("Manager"));
    }
}
