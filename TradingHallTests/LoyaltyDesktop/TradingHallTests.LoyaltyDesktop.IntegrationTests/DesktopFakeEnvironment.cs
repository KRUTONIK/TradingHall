using LoyaltyDesktop.Core;
using System.Text;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

internal sealed class DesktopFakeEnvironment
{
    private readonly DesktopCustomersApi _customersApi = new();
    private readonly DesktopOffersApi _offersApi = new();
    private readonly DesktopSalesApi _salesApi;
    private readonly DesktopTokenStore _tokenStore = new();

    public DesktopFakeEnvironment()
    {
        _salesApi = new DesktopSalesApi(_customersApi, _offersApi);
        Session = new SessionContext();
        Auth = new AuthenticationService(new DesktopAuthApi(), Session, _tokenStore, new InputValidator());
        RoleAccess = new RoleAccessService();
        CustomerCards = new CustomerCardService(_customersApi, _offersApi, Session, new InputValidator());
        PurchaseWorkflow = new PurchaseWorkflowService(_salesApi, Printer, new DesktopClientOptions(), Session, new InputValidator());
        DeviceNotifications = new DeviceNotificationService(Terminal);
        Reports = new ReportsService(new DesktopReportsApi(_customersApi), Session);
        LoyaltySettings = new LoyaltySettingsService(_offersApi, new DesktopReferenceApi(), Session, RoleAccess);
        PurchaseInbox = new FakePurchaseInboxFeed();
        OperationCoordinator = new PurchaseOperationCoordinator();
    }

    public SessionContext Session { get; }
    public AuthenticationService Auth { get; }
    public RoleAccessService RoleAccess { get; }
    public CustomerCardService CustomerCards { get; }
    public PurchaseWorkflowService PurchaseWorkflow { get; }
    public DeviceNotificationService DeviceNotifications { get; }
    public ReportsService Reports { get; }
    public LoyaltySettingsService LoyaltySettings { get; }
    public DesktopPrinter Printer { get; } = new();
    public DesktopTerminal Terminal { get; } = new();
    public FakePurchaseInboxFeed PurchaseInbox { get; }
    public PurchaseOperationCoordinator OperationCoordinator { get; }
}
