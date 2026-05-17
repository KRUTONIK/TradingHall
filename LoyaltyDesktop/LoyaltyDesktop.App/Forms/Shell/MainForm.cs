
namespace LoyaltyDesktop.App.Forms.Shell;

public partial class MainForm : Form
{
    private readonly DesktopClientOptions _options;
    private readonly SessionContext _sessionContext;
    private readonly RoleAccessService _roleAccessService;
    private readonly CustomerCardService _customerCardService;
    private readonly PurchaseWorkflowService _purchaseWorkflowService;
    private readonly DeviceNotificationService _deviceNotificationService;
    private readonly ReportsService _reportsService;
    private readonly LoyaltySettingsService _loyaltySettingsService;
    private readonly AuthenticationService _authenticationService;
    private readonly BufferedTerminalDisplayAdapter _terminalDisplayAdapter;
    private readonly ReceiptPrinterAdapter _receiptPrinterAdapter;
    private readonly IPurchaseInboxFeed _purchaseInboxFeed;
    private readonly PurchaseOperationCoordinator _operationCoordinator;
    private readonly CalculationNotificationPublisher _calculationPublisher;
    private readonly System.Windows.Forms.Timer _receiptStatusTimer;
    private CancellationTokenSource? _receiptWatchCts;

    private CustomerCardModel? _currentCustomer;
    private IReadOnlyCollection<ProductReferenceModel> _products = Array.Empty<ProductReferenceModel>();
    private IReadOnlyCollection<CategoryReferenceModel> _categories = Array.Empty<CategoryReferenceModel>();
    private PurchaseLoyaltyResultModel? _lastCalculation;
    private bool _bootstrapStarted;
    private bool _closing;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool RequestSwitchUser { get; private set; }

    public MainForm(
        DesktopClientOptions options,
        SessionContext sessionContext,
        RoleAccessService roleAccessService,
        CustomerCardService customerCardService,
        PurchaseWorkflowService purchaseWorkflowService,
        DeviceNotificationService deviceNotificationService,
        ReportsService reportsService,
        LoyaltySettingsService loyaltySettingsService,
        AuthenticationService authenticationService,
        BufferedTerminalDisplayAdapter terminalDisplayAdapter,
        ReceiptPrinterAdapter receiptPrinterAdapter,
        IPurchaseInboxFeed purchaseInboxFeed,
        PurchaseOperationCoordinator operationCoordinator)
    {
        _options = options;
        _sessionContext = sessionContext;
        _roleAccessService = roleAccessService;
        _customerCardService = customerCardService;
        _purchaseWorkflowService = purchaseWorkflowService;
        _deviceNotificationService = deviceNotificationService;
        _reportsService = reportsService;
        _loyaltySettingsService = loyaltySettingsService;
        _authenticationService = authenticationService;
        _terminalDisplayAdapter = terminalDisplayAdapter;
        _receiptPrinterAdapter = receiptPrinterAdapter;
        _purchaseInboxFeed = purchaseInboxFeed;
        _operationCoordinator = operationCoordinator;
        _calculationPublisher = new CalculationNotificationPublisher(options);
        _receiptStatusTimer = new System.Windows.Forms.Timer { Interval = 1500 };
        _receiptStatusTimer.Tick += ReceiptStatusTimer_Tick;

        InitializeComponent();
        InitializeShell();

        Shown += MainForm_Shown;
        FormClosing += MainForm_FormClosing;
        FormClosed += MainForm_FormClosed;
        _purchaseInboxFeed.PurchaseReceived += PurchaseInboxFeed_PurchaseReceived;
        _purchaseInboxFeed.StatusChanged += PurchaseInboxFeed_StatusChanged;
    }

    private void InitializeShell()
    {
        TextBoxInputRestrictions.ApplyRussianPhoneMask(textBoxPurchaseCustomerPhone);
        TextBoxInputRestrictions.ApplyRussianPhoneMask(textBoxOpsCustomerPhone);

        textBoxDeviceCode.Text = _options.WorkstationCode;
        textBoxDeviceCode.ReadOnly = true;
        textBoxWorkstation.Text = _options.WorkstationCode;
        textBoxPurchaseCustomerPhone.Text = string.Empty;
        textBoxOpsCustomerPhone.Text = string.Empty;
        labelCurrentRole.Text = BuildCurrentUserLabel();
        labelPurchaseCustomerInfo.Text = "Клиент для текущей покупки не выбран";
        labelOpsCustomerInfo.Text = "Клиент не выбран";
        labelIncomingPurchase.Text = "Ожидается информация о покупке из очереди ERP.";
        labelWorkstationStatus.Text = "Рабочее место не подготовлено";
        labelQueueStatus.Text = "Очередь RabbitMQ не подключена";
        labelCurrentReceipt.Text = "Текущий чек ERP: —";
        textBoxTerminal.Text = string.Empty;
        textBoxOperationResult.Text = "Сначала дождитесь входящей покупки, затем выберите клиента, бонусы и купон и выполните предварительный расчёт.";
        textBoxOffersStatus.Text = "Справочники и каталог ещё не загружены.";
        textBoxReportsStatus.Text = "Выберите период и нажмите «Сформировать отчёт».";

        dataGridViewReceiptItems.AutoGenerateColumns = true;
        dataGridViewReceiptItems.DataSource = new BindingSource { DataSource = new List<ReceiptItemRow>() };
        ConfigureMainGrids();

        buttonConfirm.Visible = false;
        buttonRollback.Visible = false;
        buttonSwitchUser.Text = "Сменить пользователя";

        RebuildTabs();
        ApplyWorkflowState();
    }

    private void ConfigureMainGrids()
    {
        ConfigureReportsGrid();
        ConfigureOffersGrid(dataGridViewActiveOffers);
        ConfigureOffersGrid(dataGridViewInactiveOffers);
    }




    private static void AddGridColumn(DataGridView grid, string property, string caption, string? format = null)
    {
        var column = new DataGridViewTextBoxColumn
        {
            DataPropertyName = property,
            HeaderText = caption,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        };
        if (!string.IsNullOrWhiteSpace(format))
            column.DefaultCellStyle.Format = format;
        grid.Columns.Add(column);
    }

    private string BuildCurrentUserLabel()
    {
        var token = _sessionContext.CurrentToken;
        var worker = token?.ActorId is { Length: > 0 }
            ? $"№{token.ActorId}"
            : token?.DisplayName ?? token?.Login ?? "—";
        return $"Работник: {worker} | Роль: {TranslateRole(_sessionContext.Role)}";
    }

    private static string TranslateRole(string role) => role switch
    {
        "Manager" => "Менеджер",
        "Cashier" => "Кассир",
        "Client" => "Покупатель",
        _ => role
    };

    private void RebuildTabs()
    {
        var selectedName = tabControlMain.SelectedTab?.Name;
        tabControlMain.TabPages.Clear();
        tabControlMain.TabPages.Add(tabPagePurchase);
        tabControlMain.TabPages.Add(tabPageCustomers);
        tabControlMain.TabPages.Add(tabPageReports);
        tabControlMain.TabPages.Add(tabPageOffers);

        var canReports = _roleAccessService.CanOpenReportsTab(_sessionContext.Role);
        var canSettings = _roleAccessService.CanOpenSettingsTab(_sessionContext.Role);

        buttonRefreshReport.Enabled = canReports;
        buttonExportReport.Enabled = canReports;
        dateTimeReportFrom.Enabled = canReports;
        dateTimeReportTo.Enabled = canReports;
        dataGridViewReports.Enabled = canReports;
        textBoxReportsStatus.Text = canReports
            ? "Выберите период и нажмите «Сформировать отчёт»."
            : "Вкладка доступна только менеджеру.";
        tabPageReports.Text = canReports ? "Отчёты" : "Отчёты (только менеджер)";

        buttonRefreshOfferCatalog.Enabled = canSettings;
        buttonOpenOfferEditor.Enabled = canSettings;
        buttonEditSelectedOffer.Enabled = canSettings;
        buttonDeleteSelectedOffer.Enabled = canSettings;
        dataGridViewActiveOffers.Enabled = canSettings;
        dataGridViewInactiveOffers.Enabled = canSettings;
        textBoxOffersStatus.Text = canSettings
            ? "Каталог предложений загружен."
            : "Вкладка доступна только менеджеру.";
        tabPageOffers.Text = canSettings ? "Акции и купоны" : "Акции и купоны (только менеджер)";

        if (!string.IsNullOrWhiteSpace(selectedName))
        {
            foreach (TabPage page in tabControlMain.TabPages)
            {
                if (page.Name == selectedName)
                {
                    tabControlMain.SelectedTab = page;
                    break;
                }
            }
        }

        labelCurrentRole.Text = BuildCurrentUserLabel();
    }






































}
