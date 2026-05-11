using Xunit;
namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

public sealed class DesktopCustomerFlowIntegrationTests
{
    [Fact]
    public async Task Customer_flow_should_register_change_phone_and_read_history()
    {
        var env = new DesktopFakeEnvironment();
        await env.Auth.LoginAsync("manager", "manager123", CancellationToken.None);

        var created = await env.CustomerCards.RegisterAsync("+79990009999", "Пётр Петров", CancellationToken.None);
        var request = await env.CustomerCards.RequestRecoveryAsync("+79990001122", "Иван Иванов", "+79995550000", CancellationToken.None);
        var updated = await env.CustomerCards.ConfirmRecoveryAsync("+79990001122", "Иван Иванов", "+79995550000", "123456", CancellationToken.None);
        var history = await env.CustomerCards.GetHistoryAsync("+79995550000", CancellationToken.None);

        Assert.Equal("+79990009999", created.Phone);
        Assert.Equal("+79995550000", request.Target);
        Assert.Equal("+79995550000", updated.Phone);
        Assert.Empty(history);
    }

    [Fact]
    public async Task Customer_flow_should_show_terminal_info()
    {
        var env = new DesktopFakeEnvironment();
        await env.Auth.LoginAsync("cashier", "cashier123", CancellationToken.None);

        var terminal = await env.CustomerCards.GetTerminalInfoAsync("+79990001122", CancellationToken.None);
        var text = env.DeviceNotifications.ShowCustomerSummary(terminal);

        Assert.Contains("Иван Иванов", text);
        Assert.Contains("500", text);
    }
}
