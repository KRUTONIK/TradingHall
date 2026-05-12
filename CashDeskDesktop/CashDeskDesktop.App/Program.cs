using CashDeskDesktop.App.Api;
using CashDeskDesktop.App.Forms;
using CashDeskDesktop.App.Services.Scale;

namespace CashDeskDesktop.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        var config = ClientConfig.Load();
        using var apiClient = new CashDeskApiClient(config.CashDeskApi.BaseUrl);
        apiClient.SetWorkstationCode(config.Workstation.WorkstationCode, Environment.MachineName);
        using var loginForm = new LoginForm(apiClient);

        if (loginForm.ShowDialog() != DialogResult.OK || loginForm.LoginResponse is null)
        {
            return;
        }

        Application.Run(new MainForm(apiClient, loginForm.LoginResponse, config, new FakeScaleService()));
    }
}
