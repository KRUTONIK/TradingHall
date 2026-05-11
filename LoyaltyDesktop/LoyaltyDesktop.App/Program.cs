using LoyaltyDesktop.App.Adapters;
using LoyaltyDesktop.App.Forms;
using LoyaltyDesktop.Core;
using Microsoft.Extensions.Configuration;

namespace LoyaltyDesktop.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

        var options = configuration.GetSection("Desktop").Get<DesktopClientOptions>() ?? new DesktopClientOptions();
        var loyaltyHttp = new HttpClient { BaseAddress = new Uri(options.LoyaltyBaseUrl), Timeout = TimeSpan.FromSeconds(15) };

        var session = new SessionContext();
        var validator = new InputValidator();
        var tokenStore = new FileTokenStore();
        var auth = new AuthenticationService(new AuthApiClient(loyaltyHttp), session, tokenStore, validator);
        var roleAccess = new RoleAccessService();
        var terminalAdapter = new BufferedTerminalDisplayAdapter();
        var printer = new ReceiptPrinterAdapter();
        var customerService = new CustomerCardService(new CustomersApiClient(loyaltyHttp), new OffersApiClient(loyaltyHttp), session, validator);
        var purchaseService = new PurchaseWorkflowService(new SalesApiClient(loyaltyHttp), printer, options, session, validator);
        var deviceService = new DeviceNotificationService(terminalAdapter);
        var reportsService = new ReportsService(new ReportsApiClient(loyaltyHttp), session);
        var settingsService = new LoyaltySettingsService(new OffersApiClient(loyaltyHttp), new ReferenceDataApiClient(loyaltyHttp), session, roleAccess);

        while (true)
        {
            using var login = new LoginForm(auth);
            if (login.ShowDialog() != DialogResult.OK)
                return;

            using var purchaseInbox = new RabbitMqPurchaseInboxFeed(options);
            var coordinator = new PurchaseOperationCoordinator();
            using var main = new MainForm(
                options,
                session,
                roleAccess,
                customerService,
                purchaseService,
                deviceService,
                reportsService,
                settingsService,
                auth,
                terminalAdapter,
                printer,
                purchaseInbox,
                coordinator);

            Application.Run(main);

            if (!main.RequestSwitchUser)
                return;
        }
    }
}
