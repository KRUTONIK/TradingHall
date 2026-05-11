using System.Text.Json;
using CashDeskDesktop.App;
using CashDeskDesktop.App.Api;
using Xunit;

namespace TradingHallTests.CashDeskDesktopTests.IntegrationTests;

public sealed class CashDeskDesktopConfigurationIntegrationTests : IDisposable
{
    private readonly string _oldDirectory;
    private readonly string _tempDirectory;

    public CashDeskDesktopConfigurationIntegrationTests()
    {
        _oldDirectory = Environment.CurrentDirectory;
        _tempDirectory = Path.Combine(Path.GetTempPath(), "cashdesk-desktop-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDirectory);
        Environment.CurrentDirectory = _tempDirectory;
    }

    [Fact]
    public void ClientConfig_Load_ShouldReadAppsettingsJson()
    {
        File.WriteAllText("appsettings.json", JsonSerializer.Serialize(new
        {
            cashDeskApi = new { baseUrl = "http://cashdesk-test:8083" },
            workstation = new { workstationCode = "WS-77" }
        }));

        var config = ClientConfig.Load();

        Assert.Equal("http://cashdesk-test:8083", config.CashDeskApi.BaseUrl);
        Assert.Equal("WS-77", config.Workstation.WorkstationCode);
    }

    [Fact]
    public void CashDeskApiClient_ShouldCreateAllDomainApiClients()
    {
        using var client = new CashDeskApiClient("http://localhost:8083");

        Assert.NotNull(client.Auth);
        Assert.NotNull(client.Workstation);
        Assert.NotNull(client.Shift);
        Assert.NotNull(client.Receipt);
        Assert.NotNull(client.Payment);
        Assert.NotNull(client.Fiscal);
        Assert.NotNull(client.Invoice);
        Assert.NotNull(client.Sync);
        Assert.NotNull(client.Admin);
    }

    public void Dispose()
    {
        Environment.CurrentDirectory = _oldDirectory;
        try
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
        catch
        {
            // best effort cleanup for test temp directory
        }
    }
}
