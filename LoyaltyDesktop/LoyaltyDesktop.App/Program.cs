using Microsoft.Extensions.Configuration;
using System.Text;

namespace LoyaltyDesktop.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        ApplicationConfiguration.Initialize();

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.local.json", optional: true)
            .Build();

        var options = configuration.GetSection("Desktop").Get<DesktopClientOptions>() ?? new DesktopClientOptions();
        ApplyEnvironmentOverrides(options);
        var loyaltyHttp = new HttpClient { BaseAddress = new Uri(options.LoyaltyBaseUrl), Timeout = TimeSpan.FromSeconds(15) };

        var session = new SessionContext();
        var validator = new InputValidator();
        var tokenStore = new FileTokenStore();
        var auth = new AuthenticationService(new AuthApiClient(loyaltyHttp), session, tokenStore, validator);
        var roleAccess = new RoleAccessService();
        var terminalAdapter = new BufferedTerminalDisplayAdapter(options);
        var printer = new ReceiptPrinterAdapter(options);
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

    private static void ApplyEnvironmentOverrides(DesktopClientOptions options)
    {
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_LOYALTY_BASE_URL"),
            value => options.LoyaltyBaseUrl = value);
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_WORKSTATION_CODE"),
            value => options.WorkstationCode = value);
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_MACHINE_NAME"),
            value => options.MachineName = value);
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_RABBITMQ_HOST"),
            value => options.RabbitMqHost = value);
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_RABBITMQ_USERNAME"),
            value => options.RabbitMqUsername = value);
        ApplyIfPresent(Environment.GetEnvironmentVariable("TRADING_HALL_RABBITMQ_PASSWORD"),
            value => options.RabbitMqPassword = value);
    }

    private static void ApplyIfPresent(string? value, Action<string> apply)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            apply(value);
        }
    }
}
