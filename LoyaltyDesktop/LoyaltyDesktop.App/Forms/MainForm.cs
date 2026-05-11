using LoyaltyDesktop.App.Adapters;
using LoyaltyDesktop.Core;

namespace LoyaltyDesktop.App.Forms;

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
        buttonCreateTestPurchase.Visible = false;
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


    private void ConfigureReportsGrid()
    {
        dataGridViewReports.AutoGenerateColumns = false;
        dataGridViewReports.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        dataGridViewReports.MultiSelect = false;
        dataGridViewReports.Columns.Clear();
        AddGridColumn(dataGridViewReports, "Name", "Покупатель");
        AddGridColumn(dataGridViewReports, "Phone", "Телефон");
        AddGridColumn(dataGridViewReports, "BonusBalance", "Баланс", "0.##");
        AddGridColumn(dataGridViewReports, "PurchasesCount", "Покупок");
        AddGridColumn(dataGridViewReports, "EarnedBonuses", "Начислено", "0.##");
        AddGridColumn(dataGridViewReports, "SpentBonuses", "Списано", "0.##");
    }

    private static void ConfigureOffersGrid(DataGridView grid)
    {
        grid.AutoGenerateColumns = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.Columns.Clear();
        AddGridColumn(grid, "OfferTypeDisplay", "Тип");
        AddGridColumn(grid, "StatusDisplay", "Статус");
        AddGridColumn(grid, "Name", "Название");
        AddGridColumn(grid, "Code", "Промокод");
        AddGridColumn(grid, "OwnerCustomerPhone", "Телефон");
        AddGridColumn(grid, "DiscountDisplay", "Скидка");
        AddGridColumn(grid, "BonusDisplay", "Бонусы");
        AddGridColumn(grid, "ApplicabilityDisplay", "Применимость");
        AddGridColumn(grid, "MinReceiptAmount", "Мин. чек", "0.##");
        AddGridColumn(grid, "StartDate", "Начало", "dd.MM.yyyy");
        AddGridColumn(grid, "EndDate", "Окончание", "dd.MM.yyyy");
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

    private async void MainForm_Shown(object? sender, EventArgs e)
    {
        if (_bootstrapStarted)
            return;

        _bootstrapStarted = true;
        await RunWithHandlingAsync(async () =>
        {
            RebuildTabs();
            await EnsureWorkstationAndQueueAsync();
            await _purchaseInboxFeed.StartAsync(CancellationToken.None);
            if (_roleAccessService.CanOpenSettingsTab(_sessionContext.Role))
            {
                await LoadReferenceDataAsync();
                await ReloadOfferCatalogAsync();
            }
            RebuildTabs();
            ApplyWorkflowState();
        });
    }

    private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        _closing = true;
        _receiptStatusTimer.Stop();
        try { _receiptWatchCts?.Cancel(); } catch { }
        _purchaseInboxFeed.PurchaseReceived -= PurchaseInboxFeed_PurchaseReceived;
        _purchaseInboxFeed.StatusChanged -= PurchaseInboxFeed_StatusChanged;
        try { _ = _purchaseInboxFeed.StopAsync(CancellationToken.None); } catch { }
    }

    private void MainForm_FormClosed(object? sender, FormClosedEventArgs e)
    {
        try { _purchaseInboxFeed.Dispose(); } catch { }
    }

    private async Task EnsureWorkstationAndQueueAsync()
    {
        var ensured = await _purchaseWorkflowService.EnsureWorkstationAsync(textBoxWorkstation.Text.Trim(), CancellationToken.None);
        _operationCoordinator.SetWorkstationReady(ensured.IsReady);
        labelWorkstationStatus.Text = ensured.IsReady
            ? $"Рабочее место готово: {ensured.QueueName}"
            : $"Рабочее место ожидает модуль лояльности: {ensured.QueueName}";
        ApplyWorkflowState();
    }

    private void PurchaseInboxFeed_StatusChanged(object? sender, InboxStatusChangedEventArgs e)
    {
        if (_closing || IsDisposed)
            return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => PurchaseInboxFeed_StatusChanged(sender, e)));
            return;
        }

        labelQueueStatus.Text = e.Status;
        if (e.Connected)
            textBoxOperationResult.Text = "Подключение к очереди выполнено. Ожидается покупка из ERP/кассы.";
    }

    private void PurchaseInboxFeed_PurchaseReceived(object? sender, PendingPurchaseReceivedEventArgs e)
    {
        if (_closing || IsDisposed)
            return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => PurchaseInboxFeed_PurchaseReceived(sender, e)));
            return;
        }

        _operationCoordinator.AttachPurchase(e.Purchase);
        _lastCalculation = null;
        _operationCoordinator.ClearCustomer();
        _currentCustomer = null;
        textBoxPurchaseCustomerPhone.Clear();
        labelPurchaseCustomerInfo.Text = "Клиент для текущей покупки не выбран";
        textBoxTerminal.Clear();
        textBoxDeviceCode.Text = e.Purchase.WorkstationCode;
        textBoxWorkstation.Text = e.Purchase.WorkstationCode;
        labelIncomingPurchase.Text = $"Из очереди получена покупка: чек {e.Purchase.ReceiptId}, сумма {e.Purchase.InitialAmount:0.##}, позиций: {e.Purchase.Items.Count}";
        labelCurrentReceipt.Text = $"Ожидает обработки чек ERP: {e.Purchase.ReceiptId}";
        dataGridViewReceiptItems.DataSource = e.Purchase.Items.Select(x => new ReceiptItemRow
        {
            ProductId = x.ProductId,
            Quantity = x.Quantity,
            Price = x.Price,
            CategoryId = x.CategoryId
        }).ToList();
        textBoxOperationResult.Text = "Покупка получена из очереди ERP. Выберите клиента, задайте бонусы и купон и нажмите «Рассчитать». После этого решение об оплате принимается на тестовой кассе.";
        ApplyWorkflowState();
    }

    private void ApplyWorkflowState()
    {
        buttonSearchCustomer.Enabled = _operationCoordinator.CanSearchCustomer;
        buttonCalculate.Enabled = _operationCoordinator.CanCalculate;
        buttonConfirm.Enabled = false;
        buttonRollback.Enabled = false;
        buttonCreateTestPurchase.Enabled = false;

        buttonOpsSearchCustomer.Enabled = _roleAccessService.CanOpenCustomerOperationsTab(_sessionContext.Role);
        buttonOpenRegistration.Enabled = _roleAccessService.CanOpenCustomerOperationsTab(_sessionContext.Role);
        buttonOpenRecovery.Enabled = _roleAccessService.CanOpenCustomerOperationsTab(_sessionContext.Role);
        buttonOpenManualOperations.Enabled = _currentCustomer is not null && _roleAccessService.CanExecuteManualOperations(_sessionContext.Role);
        buttonOpenHistory.Enabled = _currentCustomer is not null;
    }

    private async void buttonEnsureWorkstation_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(EnsureWorkstationAndQueueAsync);
    }

    private async void buttonSearchCustomer_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            var customer = await _customerCardService.SearchAsync(textBoxPurchaseCustomerPhone.Text.Trim(), CancellationToken.None);
            await SetCurrentCustomerAsync(customer, updatePurchasePhone: true, updateOpsPhone: true, refreshTerminal: true);
        });
    }

    private async void buttonOpsSearchCustomer_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            var customer = await _customerCardService.SearchAsync(textBoxOpsCustomerPhone.Text.Trim(), CancellationToken.None);
            await SetCurrentCustomerAsync(customer, updatePurchasePhone: true, updateOpsPhone: true, refreshTerminal: false);
        });
    }

    private async Task SetCurrentCustomerAsync(CustomerCardModel customer, bool updatePurchasePhone, bool updateOpsPhone, bool refreshTerminal)
    {
        _currentCustomer = customer;
        _operationCoordinator.SelectCustomer(customer);
        if (updatePurchasePhone)
            textBoxPurchaseCustomerPhone.Text = customer.Phone;
        if (updateOpsPhone)
            textBoxOpsCustomerPhone.Text = customer.Phone;

        var summary = $"{customer.Name} | {customer.Phone} | бонусы: {customer.BonusBalance:0.##}";
        labelPurchaseCustomerInfo.Text = summary;
        labelOpsCustomerInfo.Text = summary;

        if (refreshTerminal)
        {
            var terminal = await _customerCardService.GetTerminalInfoAsync(customer.Phone, CancellationToken.None);
            textBoxTerminal.Text = _deviceNotificationService.ShowCustomerSummary(terminal);
        }
        else
        {
            textBoxOpsSummary.Text = _deviceNotificationService.ShowCustomerSummary(customer);
        }

        ApplyWorkflowState();
    }

    private async void buttonCalculate_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            if (!_operationCoordinator.CanCalculate || _operationCoordinator.CurrentPurchase is null)
                throw new InvalidOperationException("Операции по покупке разблокируются только после получения покупки из очереди и выбора клиента.");

            var incoming = _operationCoordinator.CurrentPurchase;
            var items = BuildItemsFromGrid();
            var request = new CalculatePurchaseRequestModel(
                incoming.WorkstationCode,
                string.IsNullOrWhiteSpace(textBoxPurchaseCustomerPhone.Text) ? null : textBoxPurchaseCustomerPhone.Text.Trim(),
                incoming.InitialAmount,
                string.IsNullOrWhiteSpace(textBoxCouponCode.Text) ? null : textBoxCouponCode.Text.Trim(),
                numericRequestedBonuses.Value,
                incoming.WorkstationCode,
                items);

            _lastCalculation = await _purchaseWorkflowService.CalculateAsync(request, CancellationToken.None);
            await _calculationPublisher.PublishAsync(incoming, _lastCalculation, CancellationToken.None);
            _receiptStatusTimer.Stop();
            StartReceiptWatcher(_lastCalculation.ReceiptId);
            labelCurrentReceipt.Text = $"Текущий чек ERP: {_lastCalculation.ReceiptId} | статус: {_lastCalculation.Status}";
            textBoxOperationResult.Text =
                $"Предварительный расчёт выполнен и отправлен на кассу.\r\n" +
                $"Итог: {_lastCalculation.FinalAmount:0.##}\r\n" +
                $"Скидка: {_lastCalculation.DiscountAmount:0.##}\r\n" +
                $"Списано бонусов: {_lastCalculation.SpentBonuses:0.##}\r\n" +
                $"Начислено бонусов: {_lastCalculation.EarnedBonuses:0.##}\r\n" +
                $"Применённые предложения: {string.Join(", ", _lastCalculation.AppliedOfferIds)}\r\n" +
                $"Ожидается решение кассы: оплата прошла или не прошла.";

            if (_lastCalculation.TerminalInfo is not null)
                textBoxTerminal.Text = _deviceNotificationService.ShowPurchasePreview(_lastCalculation.TerminalInfo, _lastCalculation.FinalAmount, _lastCalculation.DiscountAmount);

            ApplyWorkflowState();
        });
    }

    private async void buttonConfirm_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            if (_lastCalculation is null)
                throw new InvalidOperationException("Сначала выполните расчёт чека.");

            var result = await _purchaseWorkflowService.ConfirmAsync(_lastCalculation.ReceiptId, textBoxWorkstation.Text.Trim(), CancellationToken.None);
            labelCurrentReceipt.Text = $"Текущий чек: {result.ReceiptId} | статус: {result.Status}";
            textBoxOperationResult.Text = result.Message;
            textBoxTerminal.Text = _deviceNotificationService.ShowSuccessMessage("Покупка оплачена и подтверждена.");

            if (result.CouponsToPrint.Count > 0)
            {
                using var preview = new CouponPreviewForm(result.CouponsToPrint, _receiptPrinterAdapter.LastPrintedText);
                preview.ShowDialog(this);
            }

            if (!string.IsNullOrWhiteSpace(textBoxPurchaseCustomerPhone.Text))
            {
                var customer = await _customerCardService.SearchAsync(textBoxPurchaseCustomerPhone.Text.Trim(), CancellationToken.None);
                await SetCurrentCustomerAsync(customer, updatePurchasePhone: true, updateOpsPhone: true, refreshTerminal: false);
            }

            ClearPurchaseAfterWorkflow("Покупка проведена. Ожидается следующий чек из очереди ERP.");
        });
    }

    private async void buttonRollback_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            if (_lastCalculation is null)
                throw new InvalidOperationException("Сначала выполните расчёт чека.");

            var result = await _purchaseWorkflowService.RollbackAsync(_lastCalculation.ReceiptId, textBoxWorkstation.Text.Trim(), "Отмена на кассе", CancellationToken.None);
            labelCurrentReceipt.Text = $"Текущий чек: {result.ReceiptId} | статус: {result.Status}";
            textBoxOperationResult.Text = result.Message;
            textBoxTerminal.Text = _deviceNotificationService.ShowSuccessMessage("Оплата отменена. Начисления и списания не применены.");
            ClearPurchaseAfterWorkflow("Текущая покупка отменена. Ожидается следующий чек из очереди ERP.");
        });
    }

    private void ClearPurchaseAfterWorkflow(string message, string? terminalMessage = null)
    {
        _lastCalculation = null;
        _receiptStatusTimer.Stop();
        try { _receiptWatchCts?.Cancel(); } catch { }
        _receiptWatchCts = null;
        _operationCoordinator.ClearPurchase();
        _operationCoordinator.ClearCustomer();
        _currentCustomer = null;
        textBoxPurchaseCustomerPhone.Clear();
        labelPurchaseCustomerInfo.Text = "Клиент для текущей покупки не выбран";
        labelIncomingPurchase.Text = "Ожидается информация о покупке из очереди ERP.";
        labelCurrentReceipt.Text = "Текущий чек ERP: —";
        dataGridViewReceiptItems.DataSource = new List<ReceiptItemRow>();
        textBoxCouponCode.Clear();
        numericRequestedBonuses.Value = 0;
        textBoxTerminal.Text = terminalMessage ?? string.Empty;
        textBoxOperationResult.Text = message;
        ApplyWorkflowState();
    }

    private async void buttonOpenRegistration_Click(object sender, EventArgs e)
    {
        using var form = new CustomerRegistrationForm(_customerCardService);
        if (form.ShowDialog(this) == DialogResult.OK && form.CreatedCustomer is not null)
            await SetCurrentCustomerAsync(form.CreatedCustomer, updatePurchasePhone: true, updateOpsPhone: true, refreshTerminal: false);
    }

    private async void buttonOpenRecovery_Click(object sender, EventArgs e)
    {
        using var form = new CustomerRecoveryForm(_customerCardService);
        if (form.ShowDialog(this) == DialogResult.OK && form.UpdatedCustomer is not null)
            await SetCurrentCustomerAsync(form.UpdatedCustomer, updatePurchasePhone: true, updateOpsPhone: true, refreshTerminal: false);
    }

    private async void buttonOpenManualOperations_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            if (_currentCustomer is null)
                _currentCustomer = await _customerCardService.SearchAsync(textBoxOpsCustomerPhone.Text.Trim(), CancellationToken.None);

            using var form = new ManualOperationForm(_customerCardService, _currentCustomer);
            if (form.ShowDialog(this) == DialogResult.OK && form.UpdatedCustomer is not null)
                await SetCurrentCustomerAsync(form.UpdatedCustomer, updatePurchasePhone: true, updateOpsPhone: true, refreshTerminal: false);
        });
    }

    private async void buttonOpenHistory_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            if (_currentCustomer is null)
                _currentCustomer = await _customerCardService.SearchAsync(textBoxOpsCustomerPhone.Text.Trim(), CancellationToken.None);

            var history = await _customerCardService.GetHistoryAsync(_currentCustomer.Phone, CancellationToken.None);
            var offers = await _customerCardService.GetCouponsAsync(_currentCustomer.Phone, CancellationToken.None);
            using var form = new CustomerHistoryForm(_currentCustomer, history, offers);
            form.ShowDialog(this);
        });
    }

    private async void buttonRefreshReport_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            var from = dateTimeReportFrom.Value.Date.ToUniversalTime();
            var toExclusive = dateTimeReportTo.Value.Date.AddDays(1).ToUniversalTime();
            if (toExclusive <= from)
                throw new DesktopApiException("validation_failed", "Дата окончания периода не может быть раньше даты начала.");

            var report = await _reportsService.GetBuyerActivityAsync(from, toExclusive, CancellationToken.None);
            var rows = report.ToList();
            dataGridViewReports.DataSource = rows;
            textBoxReportsStatus.Text = $"Сформировано строк: {rows.Count}. Период: {dateTimeReportFrom.Value:dd.MM.yyyy} — {dateTimeReportTo.Value:dd.MM.yyyy}.";
        });
    }

    private async void buttonExportReport_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            var from = dateTimeReportFrom.Value.Date.ToUniversalTime();
            var toExclusive = dateTimeReportTo.Value.Date.AddDays(1).ToUniversalTime();
            if (toExclusive <= from)
                throw new DesktopApiException("validation_failed", "Дата окончания периода не может быть раньше даты начала.");

            using var save = new SaveFileDialog { Filter = "CSV|*.csv", FileName = "buyer-activity.csv" };
            if (save.ShowDialog(this) == DialogResult.OK)
            {
                var csv = await _reportsService.ExportCsvAsync(from, toExclusive, CancellationToken.None);
                await File.WriteAllTextAsync(save.FileName, csv, CancellationToken.None);
                MessageBox.Show(this, "Отчёт сохранён. CSV сформирован сервером.", "Экспорт", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        });
    }

    private async Task LoadReferenceDataAsync()
    {
        _products = await _loyaltySettingsService.GetProductsAsync(CancellationToken.None);
        _categories = await _loyaltySettingsService.GetCategoriesAsync(CancellationToken.None);
    }

    private async Task ReloadOfferCatalogAsync()
    {
        var catalog = await _loyaltySettingsService.GetCatalogAsync(CancellationToken.None);
        var now = DateTime.UtcNow;
        bool IsActive(PersonalOfferModel x) => string.Equals(x.StatusType, "Active", StringComparison.OrdinalIgnoreCase)
            && x.StartDate <= now
            && x.EndDate >= now;
        var active = catalog.Where(IsActive).OrderBy(x => x.EndDate).ToList();
        var inactive = catalog.Where(x => !IsActive(x)).OrderByDescending(x => x.EndDate).ToList();
        dataGridViewActiveOffers.DataSource = active;
        dataGridViewInactiveOffers.DataSource = inactive;
        dataGridViewActiveOffers.ClearSelection();
        dataGridViewInactiveOffers.ClearSelection();
        textBoxOffersStatus.Text = $"Активных: {active.Count}. Архивных: {inactive.Count}.";
    }

    private PersonalOfferModel? GetSelectedOffer()
    {
        if (dataGridViewActiveOffers.CurrentRow?.DataBoundItem is PersonalOfferModel active
            && dataGridViewActiveOffers.SelectedRows.Count > 0)
            return active;

        if (dataGridViewInactiveOffers.CurrentRow?.DataBoundItem is PersonalOfferModel inactive
            && dataGridViewInactiveOffers.SelectedRows.Count > 0)
            return inactive;

        return dataGridViewActiveOffers.CurrentRow?.DataBoundItem as PersonalOfferModel
               ?? dataGridViewInactiveOffers.CurrentRow?.DataBoundItem as PersonalOfferModel;
    }

    private async void buttonRefreshOfferCatalog_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            if (_products.Count == 0 || _categories.Count == 0)
                await LoadReferenceDataAsync();
            await ReloadOfferCatalogAsync();
        });
    }

    private async void buttonOpenOfferEditor_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            if (_products.Count == 0 || _categories.Count == 0)
                await LoadReferenceDataAsync();

            using var form = new PersonalOfferEditorForm(_products, _categories);
            if (form.ShowDialog(this) == DialogResult.OK && form.Offer is not null)
            {
                var saved = await _loyaltySettingsService.SaveOfferAsync(form.Offer, CancellationToken.None);
                textBoxOffersStatus.Text = $"Сохранено: {saved.Name}";
                await ReloadOfferCatalogAsync();
            }
        });
    }

    private async void buttonEditSelectedOffer_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            var current = GetSelectedOffer() ?? throw new InvalidOperationException("Выберите акцию или купон для редактирования.");
            if (_products.Count == 0 || _categories.Count == 0)
                await LoadReferenceDataAsync();

            using var form = new PersonalOfferEditorForm(_products, _categories, current);
            if (form.ShowDialog(this) == DialogResult.OK && form.Offer is not null)
            {
                var saved = await _loyaltySettingsService.SaveOfferAsync(form.Offer, CancellationToken.None);
                textBoxOffersStatus.Text = $"Обновлено: {saved.Name}";
                await ReloadOfferCatalogAsync();
            }
        });
    }

    private async void buttonDeleteSelectedOffer_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            var offer = GetSelectedOffer() ?? throw new InvalidOperationException("Выберите акцию или купон для архивации.");
            await _loyaltySettingsService.DeleteOfferAsync(offer.Id, CancellationToken.None);
            textBoxOffersStatus.Text = $"«{offer.Name}» переведено в архив.";
            await ReloadOfferCatalogAsync();
        });
    }


    private async void ReceiptStatusTimer_Tick(object? sender, EventArgs e)
    {
        if (_lastCalculation is null)
            return;

        await TryProcessReceiptStatusAsync(_lastCalculation.ReceiptId, CancellationToken.None);
    }

    private void StartReceiptWatcher(int receiptId)
    {
        try { _receiptWatchCts?.Cancel(); } catch { }
        _receiptWatchCts = new CancellationTokenSource();
        var token = _receiptWatchCts.Token;
        _ = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested && !_closing)
            {
                try
                {
                    var completed = await TryProcessReceiptStatusAsync(receiptId, token);
                    if (completed)
                        break;
                }
                catch
                {
                }

                try
                {
                    await Task.Delay(1000, token);
                }
                catch
                {
                    break;
                }
            }
        }, token);
    }

    private async Task<bool> TryProcessReceiptStatusAsync(int receiptId, CancellationToken cancellationToken)
    {
        try
        {
            var receipt = await _purchaseWorkflowService.GetReceiptStatusAsync(receiptId, cancellationToken);
            if (IsDisposed || _closing)
                return true;

            if (InvokeRequired)
            {
                await InvokeAsync(async () => await ApplyReceiptStatusAsync(receipt));
            }
            else
            {
                await ApplyReceiptStatusAsync(receipt);
            }

            return string.Equals(receipt.Status, "Confirmed", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(receipt.Status, "RolledBack", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(receipt.Status, "Failed", StringComparison.OrdinalIgnoreCase);
        }
        catch (OperationCanceledException)
        {
            return true;
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !_closing)
            {
                try
                {
                    if (InvokeRequired)
                    {
                        BeginInvoke(() => textBoxOperationResult.Text = $"Ожидание статуса ERP продолжается: {ex.Message}");
                    }
                    else
                    {
                        textBoxOperationResult.Text = $"Ожидание статуса ERP продолжается: {ex.Message}";
                    }
                }
                catch { }
            }
            return false;
        }
    }

    private async Task ApplyReceiptStatusAsync(ReceiptStatusModel receipt)
    {
        labelCurrentReceipt.Text = $"Текущий чек ERP: {receipt.Id} | статус: {receipt.Status}";

        if (string.Equals(receipt.Status, "Confirmed", StringComparison.OrdinalIgnoreCase))
        {
            _receiptStatusTimer.Stop();
            var customer = !string.IsNullOrWhiteSpace(textBoxPurchaseCustomerPhone.Text)
                ? await _customerCardService.SearchAsync(textBoxPurchaseCustomerPhone.Text.Trim(), CancellationToken.None)
                : null;
            if (customer is not null)
                await SetCurrentCustomerAsync(customer, updatePurchasePhone: true, updateOpsPhone: true, refreshTerminal: false);

            var message = customer is null
                ? "Касса подтвердила оплату. Бонусы и купоны зафиксированы. Ожидается следующая покупка из очереди ERP."
                : $"Касса подтвердила оплату. Новый баланс: {customer.BonusBalance:0.##}. Ожидается следующая покупка из очереди ERP.";
            var terminal = customer is null
                ? _deviceNotificationService.ShowSuccessMessage("Оплата завершена. Бонусы зафиксированы.")
                : _deviceNotificationService.ShowSuccessMessage($"Оплата завершена. Баланс: {customer.BonusBalance:0.##}.");
            ClearPurchaseAfterWorkflow(message, terminal);
        }
        else if (string.Equals(receipt.Status, "RolledBack", StringComparison.OrdinalIgnoreCase) || string.Equals(receipt.Status, "Failed", StringComparison.OrdinalIgnoreCase))
        {
            _receiptStatusTimer.Stop();
            ClearPurchaseAfterWorkflow("Касса отклонила оплату. Покупка сброшена. Ожидается следующая покупка из очереди ERP.", _deviceNotificationService.ShowSuccessMessage("Оплата не прошла. Изменения по бонусам не применены."));
        }
    }


    private Task InvokeAsync(Func<Task> action)
    {
        var tcs = new TaskCompletionSource();
        BeginInvoke(new MethodInvoker(async () =>
        {
            try
            {
                await action();
                tcs.SetResult();
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        }));
        return tcs.Task;
    }

    private async void buttonSwitchUser_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            RequestSwitchUser = true;
            await _authenticationService.LogoutAsync(CancellationToken.None);
            Close();
        });
    }

    private void buttonCreateTestPurchase_Click(object sender, EventArgs e)
    {
    }

    private IReadOnlyCollection<PurchaseItemInput> BuildItemsFromGrid()
    {
        var list = new List<PurchaseItemInput>();
        foreach (DataGridViewRow row in dataGridViewReceiptItems.Rows)
        {
            if (row.IsNewRow)
                continue;

            if (row.DataBoundItem is ReceiptItemRow item)
            {
                list.Add(new PurchaseItemInput(item.ProductId, item.Quantity, item.Price, item.CategoryId));
                continue;
            }

            var productId = Convert.ToInt32(row.Cells[nameof(ReceiptItemRow.ProductId)].Value ?? 0);
            var quantity = Convert.ToDecimal(row.Cells[nameof(ReceiptItemRow.Quantity)].Value ?? 0m);
            var price = Convert.ToDecimal(row.Cells[nameof(ReceiptItemRow.Price)].Value ?? 0m);
            int? categoryId = row.Cells[nameof(ReceiptItemRow.CategoryId)].Value is null ? null : Convert.ToInt32(row.Cells[nameof(ReceiptItemRow.CategoryId)].Value);
            list.Add(new PurchaseItemInput(productId, quantity, price, categoryId));
        }
        return list;
    }

    private async Task RunWithHandlingAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            UiErrorHelper.ShowError(this, ex);
        }
    }

    private sealed class ReceiptItemRow
    {
        public int ProductId { get; set; }
        public decimal Quantity { get; set; }
        public decimal Price { get; set; }
        public int? CategoryId { get; set; }
    }
}
