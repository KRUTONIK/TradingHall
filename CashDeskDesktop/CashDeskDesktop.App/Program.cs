using System.Text;
using CashDeskDesktop.App.Api;
using CashDeskDesktop.App.Forms;
using CashDeskDesktop.App.Services.Barcode;
using CashDeskDesktop.App.Services.Printing;
using CashDeskDesktop.App.Services.Scale;

namespace CashDeskDesktop.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        ApplicationConfiguration.Initialize();

        var config = ClientConfig.Load();
        var printerSettingsStore = new PrinterSettingsStore();
        var printerSettings = printerSettingsStore.Load();
        var printerService = new WindowsReceiptPrinterService(printerSettings);
        using var scaleClient = new HttpScaleClient(config.Scale);
        using var barcodeScannerClient = new HttpBarcodeScannerClient(config.BarcodeScanner);
        using var apiClient = new CashDeskApiClient(config.CashDeskApi.BaseUrl);
        apiClient.SetWorkstationCode(config.Workstation.WorkstationCode, Environment.MachineName);
        using var loginForm = new LoginForm(apiClient);

        if (loginForm.ShowDialog() != DialogResult.OK || loginForm.LoginResponse is null)
        {
            return;
        }

        Application.Run(new MainForm(
            apiClient,
            loginForm.LoginResponse,
            config,
            scaleClient,
            barcodeScannerClient,
            printerService,
            printerSettingsStore,
            printerSettings));
    }
}
