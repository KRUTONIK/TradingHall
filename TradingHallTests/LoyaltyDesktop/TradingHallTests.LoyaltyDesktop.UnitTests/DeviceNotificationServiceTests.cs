using Xunit;
using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class DeviceNotificationServiceTests
{
    [Fact]
    public void ShowCustomerSummary_should_push_text_to_terminal_adapter()
    {
        var adapter = new FakeTerminalDisplayAdapter();
        var service = new DeviceNotificationService(adapter);

        var text = service.ShowCustomerSummary(new TerminalInfoModel("Иван", "+79990001122", 500m, "Есть скидки"));

        Assert.Contains("Иван", text);
        Assert.Equal(text, adapter.LastText);
    }
}
