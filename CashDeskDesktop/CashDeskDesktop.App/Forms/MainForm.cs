using System.Diagnostics;
using CashDeskDesktop.App.Api;
using CashDeskDesktop.App.Models;
using CashDeskDesktop.App.Services.Barcode;
using CashDeskDesktop.App.Services.Printing;
using CashDeskDesktop.App.Services.Scale;

namespace CashDeskDesktop.App.Forms;

public sealed class MainForm : Form
{
    private readonly CashDeskApiClient _api;
    private readonly LoginResponse _login;
    private readonly ClientConfig _config;
    private readonly IScaleClient _scaleClient;
    private readonly IBarcodeScannerClient _barcodeScannerClient;
    private readonly IReceiptPrinterService _printerService;
    private readonly PrinterSettingsStore _printerSettingsStore;
    private readonly PrinterSettingsOptions _printerSettings;

    private LocalReceiptDto? _currentReceipt;
    private ShiftDto? _currentShift;
    private static readonly TimeSpan ReceiptPollingInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ReceiptPollingTimeout = TimeSpan.FromSeconds(75);
    private CancellationTokenSource? _receiptPollingCts;
    private Task? _receiptPollingTask;
    private string? _pollingReceiptId;
    private bool _calculationResultDialogOpen;

    private readonly Label _connectionLabel = new();
    private readonly Label _modeLabel = new();
    private readonly Label _cashierLabel = new();
    private readonly Label _workstationLabel = new();
    private readonly Label _shiftLabel = new();
    private readonly StatusStrip _statusStrip = new();
    private readonly ToolStripStatusLabel _statusText = new();

    private readonly DataGridView _receiptItemsGrid = new();
    private readonly Label _initialAmountLabel = new();
    private readonly Label _discountAmountLabel = new();
    private readonly Label _spentBonusesLabel = new();
    private readonly Label _earnedBonusesLabel = new();
    private readonly Label _finalAmountLabel = new();
    private readonly Label _paidAmountLabel = new();
    private readonly Label _remainingAmountLabel = new();
    private readonly Label _receiptStatusLabel = new();
    private readonly Label _fiscalStatusLabel = new();
    private readonly Label _paymentLabel = new();
    private readonly Label _cashierSyncNoticeLabel = new();

    private readonly DataGridView _historyGrid = new();
    private readonly Label _syncStatusLabel = new();
    private readonly DataGridView _syncQueueGrid = new();

    private readonly DataGridView _adminShiftsGrid = new();
    private readonly DataGridView _adminReceiptsGrid = new();
    private readonly DataGridView _adminOperationsGrid = new();
    private readonly Label _adminSummaryLabel = new();
    private readonly DateTimePicker _adminDateFromPicker = new();
    private readonly DateTimePicker _adminDateToPicker = new();
    private Button? _newReceiptButton;
    private Button? _recognizeBarcodeButton;
    private Button? _deleteItemButton;
    private Button? _calculateButton;
    private Button? _refreshReceiptStatusButton;
    private Button? _payButton;
    private Button? _cancelReceiptButton;

    private decimal _lastDiscountAmount;
    private decimal _lastSpentBonuses;
    private decimal _lastEarnedBonuses;

    public MainForm(
        CashDeskApiClient api,
        LoginResponse login,
        ClientConfig config,
        IScaleClient scaleClient,
        IBarcodeScannerClient barcodeScannerClient,
        IReceiptPrinterService printerService,
        PrinterSettingsStore printerSettingsStore,
        PrinterSettingsOptions printerSettings)
    {
        _api = api;
        _login = login;
        _config = config;
        _scaleClient = scaleClient;
        _barcodeScannerClient = barcodeScannerClient;
        _printerService = printerService;
        _printerSettingsStore = printerSettingsStore;
        _printerSettings = printerSettings;

        Text = "CashDesk клиент кассира";
        WindowState = FormWindowState.Maximized;
        MinimumSize = new Size(1180, 760);

        BuildLayout();
        Shown += async (_, _) => await TryAsync(InitializeAsync);
        FormClosing += (_, _) => StopReceiptPolling("форма закрывается");
    }

    private void BuildLayout()
    {
        Controls.Add(BuildTabs());
        Controls.Add(BuildTopPanel());

        _statusStrip.Items.Add(_statusText);
        _statusText.Text = "Готово";
        Controls.Add(_statusStrip);
    }

    private Control BuildTopPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 82,
            ColumnCount = 10,
            Padding = new Padding(10),
            BackColor = Color.FromArgb(245, 247, 250)
        };

        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));

        _connectionLabel.Text = "Сервер: не проверен";
        _modeLabel.Text = "Режим: не определён";
        _cashierLabel.Text = $"Кассир: {_login.DisplayName ?? _login.Role}";
        _workstationLabel.Text = $"Рабочее место: {_config.Workstation.WorkstationCode}";
        _shiftLabel.Text = "Смена: не открыта";

        panel.Controls.Add(TopLabel(_connectionLabel), 0, 0);
        panel.Controls.Add(TopLabel(_modeLabel), 1, 0);
        panel.Controls.Add(TopLabel(_cashierLabel), 2, 0);
        panel.Controls.Add(TopLabel(_workstationLabel), 3, 0);
        panel.Controls.Add(TopLabel(_shiftLabel), 4, 0);
        panel.Controls.Add(TopButton("Обновить статус", async () => await RefreshAllAsync()), 5, 0);
        panel.Controls.Add(TopButton("Проверить рабочее место", EnsureWorkstationAsync), 6, 0);
        panel.Controls.Add(TopButton("Открыть смену", OpenShiftAsync), 7, 0);
        panel.Controls.Add(TopButton("Закрыть смену", CloseShiftAsync), 8, 0);
        panel.Controls.Add(TopButton("Принтер", OpenPrinterSettingsAsync), 9, 0);

        return panel;
    }

    private static Control TopLabel(Label label)
    {
        label.Dock = DockStyle.Fill;
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.Font = new Font(label.Font.FontFamily, 10, FontStyle.Bold);
        return label;
    }

    private Button TopButton(string text, Func<Task> action)
    {
        var button = new Button
        {
            Text = text,
            Dock = DockStyle.Fill,
            Margin = new Padding(4),
            Height = 42
        };
        button.Click += async (_, _) => await TryAsync(action);
        return button;
    }

    private Task OpenPrinterSettingsAsync()
    {
        using var form = new PrinterSettingsForm(_printerService, _printerSettingsStore, _printerSettings);
        form.ShowDialog(this);
        return Task.CompletedTask;
    }

    private Control BuildTabs()
    {
        var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(12, 5) };
        tabs.TabPages.Add(BuildSaleTab());
        tabs.TabPages.Add(BuildHistoryTab());

        if (_login.IsAdmin)
        {
            tabs.TabPages.Add(BuildSyncTab());
            tabs.TabPages.Add(BuildAdminTab());
        }

        return tabs;
    }

    private TabPage BuildSaleTab()
    {
        var tab = new TabPage("Продажа");
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 2,
            Padding = new Padding(10)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 330));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));

        var bottomButtons = BuildBottomSaleButtons();
        layout.Controls.Add(BuildReceiptControls(), 0, 0);
        layout.Controls.Add(BuildReceiptGrid(), 1, 0);
        layout.Controls.Add(BuildTotalsPanel(), 2, 0);
        layout.SetColumnSpan(bottomButtons, 3);
        layout.Controls.Add(bottomButtons, 0, 1);
        tab.Controls.Add(layout);
        return tab;
    }

    private Control BuildReceiptControls()
    {
        var group = new GroupBox { Text = "Управление чеком", Dock = DockStyle.Fill, Padding = new Padding(12) };
        var panel = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, RowCount = 0, AutoSize = true };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));


        _newReceiptButton = AddButtonRow(panel, "Новый чек", CreateDraftAsync);
        _recognizeBarcodeButton = AddButtonRow(panel, "Распознать штрихкод с фото", RecognizeBarcodeFromImageAsync);
        _deleteItemButton = AddButtonRow(panel, "Удалить товар", DeleteItemAsync);

        group.Controls.Add(panel);
        return group;
    }

    private Button AddButtonRow(TableLayoutPanel panel, string text, Func<Task> action)
    {
        var row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        var button = new Button { Text = text, Dock = DockStyle.Fill, Height = 34 };
        button.Click += async (_, _) => await TryAsync(action);
        panel.Controls.Add(button, 0, row);
        panel.SetColumnSpan(button, 2);
        return button;
    }

    private Control BuildReceiptGrid()
    {
        var group = new GroupBox { Text = "Товары в чеке", Dock = DockStyle.Fill, Padding = new Padding(10) };
        _receiptItemsGrid.Dock = DockStyle.Fill;
        _receiptItemsGrid.ReadOnly = true;
        _receiptItemsGrid.AutoGenerateColumns = true;
        _receiptItemsGrid.AllowUserToAddRows = false;
        _receiptItemsGrid.AllowUserToDeleteRows = false;
        _receiptItemsGrid.EditMode = DataGridViewEditMode.EditProgrammatically;
        _receiptItemsGrid.MultiSelect = false;
        _receiptItemsGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        group.Controls.Add(_receiptItemsGrid);
        return group;
    }

    private Control BuildTotalsPanel()
    {
        var group = new GroupBox { Text = "Итоги", Dock = DockStyle.Fill, Padding = new Padding(14) };
        var panel = new FlowLayoutPanel { Dock = DockStyle.Top, FlowDirection = FlowDirection.TopDown, AutoSize = true };

        _finalAmountLabel.Font = new Font(Font.FontFamily, 18, FontStyle.Bold);
        _receiptStatusLabel.Font = new Font(Font.FontFamily, 12, FontStyle.Bold);
        _cashierSyncNoticeLabel.ForeColor = Color.DarkOrange;
        _cashierSyncNoticeLabel.AutoSize = true;

        panel.Controls.AddRange([
            _initialAmountLabel,
            _discountAmountLabel,
            _spentBonusesLabel,
            _earnedBonusesLabel,
            _finalAmountLabel,
            _paidAmountLabel,
            _remainingAmountLabel,
            _receiptStatusLabel,
            _fiscalStatusLabel,
            _paymentLabel,
            _cashierSyncNoticeLabel
        ]);

        group.Controls.Add(panel);
        RefreshReceiptView();
        return group;
    }

    private Control BuildBottomSaleButtons()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(8),
            WrapContents = false
        };

        _calculateButton = ActionButton("Рассчитать", CalculateAsync);
        panel.Controls.Add(_calculateButton);
        if (_login.IsAdmin)
        {
            _refreshReceiptStatusButton = ActionButton("Обновить чек", RefreshCurrentReceiptStatusAsync);
            panel.Controls.Add(_refreshReceiptStatusButton);
        }
        _payButton = ActionButton("Оплатить", PayAsync);
        panel.Controls.Add(_payButton);
        _cancelReceiptButton = ActionButton("Отмена чека", CancelReceiptAsync);
        panel.Controls.Add(_cancelReceiptButton);

        return panel;
    }

    private Button ActionButton(string text, Func<Task> action)
    {
        var button = new Button { Text = text, Width = 145, Height = 42, Margin = new Padding(4) };
        button.Click += async (_, _) => await TryAsync(action);
        return button;
    }

    private TabPage BuildHistoryTab()
    {
        var tab = new TabPage("История смены");
        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10) };
        var refreshButton = new Button { Text = "Обновить", Dock = DockStyle.Top, Height = 42 };
        refreshButton.Click += async (_, _) => await TryAsync(LoadHistoryAsync);

        _historyGrid.Dock = DockStyle.Fill;
        _historyGrid.ReadOnly = true;
        _historyGrid.AutoGenerateColumns = false;
        _historyGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _historyGrid.Columns.AddRange([
            new DataGridViewTextBoxColumn { HeaderText = "LocalReceiptId", DataPropertyName = nameof(ReceiptHistoryItemDto.LocalReceiptId), Width = 190 },
            new DataGridViewTextBoxColumn { HeaderText = "ErpReceiptId", DataPropertyName = nameof(ReceiptHistoryItemDto.ErpReceiptId), Width = 95 },
            new DataGridViewTextBoxColumn { HeaderText = "Status", DataPropertyName = nameof(ReceiptHistoryItemDto.Status), Width = 120 },
            new DataGridViewTextBoxColumn { HeaderText = "InitialAmount", DataPropertyName = nameof(ReceiptHistoryItemDto.InitialAmount), Width = 105, DefaultCellStyle = new DataGridViewCellStyle { Format = "N2" } },
            new DataGridViewTextBoxColumn { HeaderText = "FinalAmount", DataPropertyName = nameof(ReceiptHistoryItemDto.FinalAmount), Width = 105, DefaultCellStyle = new DataGridViewCellStyle { Format = "N2" } },
            new DataGridViewTextBoxColumn { HeaderText = "PaidAmount", DataPropertyName = nameof(ReceiptHistoryItemDto.PaidAmount), Width = 105, DefaultCellStyle = new DataGridViewCellStyle { Format = "N2" } },
            new DataGridViewTextBoxColumn { HeaderText = "PaymentType", DataPropertyName = nameof(ReceiptHistoryItemDto.PaymentType), Width = 110 },
            new DataGridViewTextBoxColumn { HeaderText = "CreatedAt", DataPropertyName = nameof(ReceiptHistoryItemDto.CreatedAt), Width = 150, DefaultCellStyle = new DataGridViewCellStyle { Format = "dd.MM.yyyy HH:mm:ss" } },
            new DataGridViewTextBoxColumn { HeaderText = "UpdatedAt", DataPropertyName = nameof(ReceiptHistoryItemDto.UpdatedAt), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, DefaultCellStyle = new DataGridViewCellStyle { Format = "dd.MM.yyyy HH:mm:ss" } }
        ]);
        _historyGrid.CellDoubleClick += async (_, _) => await TryAsync(OpenSelectedHistoryReceiptAsync);

        panel.Controls.Add(_historyGrid);
        panel.Controls.Add(refreshButton);
        tab.Controls.Add(panel);
        return tab;
    }

    private TabPage BuildSyncTab()
    {
        var tab = new TabPage("Синхронизация");
        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10) };
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 56 };

        top.Controls.Add(ActionButton("Обновить статус", LoadSyncAsync));
        top.Controls.Add(ActionButton("Запустить синхронизацию", ProcessSyncAsync));
        top.Controls.Add(ActionButton("Повторить выбранную", RetrySelectedSyncAsync));
        _syncStatusLabel.AutoSize = true;
        _syncStatusLabel.Font = new Font(Font.FontFamily, 11, FontStyle.Bold);
        _syncStatusLabel.Margin = new Padding(12, 14, 0, 0);
        top.Controls.Add(_syncStatusLabel);

        _syncQueueGrid.Dock = DockStyle.Fill;
        _syncQueueGrid.ReadOnly = true;
        _syncQueueGrid.AutoGenerateColumns = false;
        _syncQueueGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _syncQueueGrid.Columns.AddRange([
            new DataGridViewTextBoxColumn { HeaderText = "Id", DataPropertyName = nameof(SyncQueueDisplayItem.Id), Width = 70 },
            new DataGridViewTextBoxColumn { HeaderText = "Чек", DataPropertyName = nameof(SyncQueueDisplayItem.LocalReceiptId), Width = 190 },
            new DataGridViewTextBoxColumn { HeaderText = "Операция", DataPropertyName = nameof(SyncQueueDisplayItem.OperationType), Width = 220 },
            new DataGridViewTextBoxColumn { HeaderText = "Статус", DataPropertyName = nameof(SyncQueueDisplayItem.Status), Width = 170 },
            new DataGridViewTextBoxColumn { HeaderText = "Попытки", DataPropertyName = nameof(SyncQueueDisplayItem.TryCount), Width = 85 },
            new DataGridViewTextBoxColumn { HeaderText = "Последняя ошибка", DataPropertyName = nameof(SyncQueueDisplayItem.LastError), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill },
            new DataGridViewTextBoxColumn { HeaderText = "Создано", DataPropertyName = nameof(SyncQueueDisplayItem.CreatedAt), Width = 150, DefaultCellStyle = new DataGridViewCellStyle { Format = "dd.MM.yyyy HH:mm:ss" } },
            new DataGridViewTextBoxColumn { HeaderText = "Последняя попытка", DataPropertyName = nameof(SyncQueueDisplayItem.LastTryAt), Width = 150, DefaultCellStyle = new DataGridViewCellStyle { Format = "dd.MM.yyyy HH:mm:ss" } },
            new DataGridViewTextBoxColumn { HeaderText = "Завершено", DataPropertyName = nameof(SyncQueueDisplayItem.CompletedAt), Width = 150, DefaultCellStyle = new DataGridViewCellStyle { Format = "dd.MM.yyyy HH:mm:ss" } }
        ]);

        panel.Controls.Add(_syncQueueGrid);
        panel.Controls.Add(top);
        tab.Controls.Add(panel);
        return tab;
    }

    private TabPage BuildAdminTab()
    {
        var tab = new TabPage("Администратор");
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(10) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 40));

        var filtersPanel = BuildAdminFilterPanel();
        layout.Controls.Add(filtersPanel, 0, 0);
        layout.SetColumnSpan(filtersPanel, 2);

        _adminShiftsGrid.Dock = DockStyle.Fill;
        _adminShiftsGrid.ReadOnly = true;
        _adminShiftsGrid.AutoGenerateColumns = true;
        _adminShiftsGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _adminShiftsGrid.CellDoubleClick += async (_, _) => await TryAsync(OpenSelectedAdminShiftAsync);

        _adminReceiptsGrid.Dock = DockStyle.Fill;
        _adminReceiptsGrid.ReadOnly = true;
        _adminReceiptsGrid.AutoGenerateColumns = false;
        _adminReceiptsGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _adminReceiptsGrid.Columns.AddRange([
            new DataGridViewTextBoxColumn { HeaderText = "LocalReceiptId", DataPropertyName = nameof(AdminReceiptDto.LocalReceiptId), Width = 190 },
            new DataGridViewTextBoxColumn { HeaderText = "ErpReceiptId", DataPropertyName = nameof(AdminReceiptDto.ErpReceiptId), Width = 95 },
            new DataGridViewTextBoxColumn { HeaderText = "Status", DataPropertyName = nameof(AdminReceiptDto.Status), Width = 120 },
            new DataGridViewTextBoxColumn { HeaderText = "InitialAmount", DataPropertyName = nameof(AdminReceiptDto.InitialAmount), Width = 105, DefaultCellStyle = new DataGridViewCellStyle { Format = "N2" } },
            new DataGridViewTextBoxColumn { HeaderText = "FinalAmount", DataPropertyName = nameof(AdminReceiptDto.FinalAmount), Width = 105, DefaultCellStyle = new DataGridViewCellStyle { Format = "N2" } },
            new DataGridViewTextBoxColumn { HeaderText = "PaidAmount", DataPropertyName = nameof(AdminReceiptDto.PaidAmount), Width = 105, DefaultCellStyle = new DataGridViewCellStyle { Format = "N2" } },
            new DataGridViewTextBoxColumn { HeaderText = "PaymentType", DataPropertyName = nameof(AdminReceiptDto.PaymentType), Width = 110 },
            new DataGridViewTextBoxColumn { HeaderText = "CreatedAt", DataPropertyName = nameof(AdminReceiptDto.CreatedAt), Width = 150, DefaultCellStyle = new DataGridViewCellStyle { Format = "dd.MM.yyyy HH:mm:ss" } },
            new DataGridViewTextBoxColumn { HeaderText = "UpdatedAt", DataPropertyName = nameof(AdminReceiptDto.UpdatedAt), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, DefaultCellStyle = new DataGridViewCellStyle { Format = "dd.MM.yyyy HH:mm:ss" } }
        ]);
        _adminReceiptsGrid.CellDoubleClick += async (_, _) => await TryAsync(OpenSelectedAdminReceiptAsync);

        _adminOperationsGrid.Dock = DockStyle.Fill;
        _adminOperationsGrid.ReadOnly = true;
        _adminOperationsGrid.AutoGenerateColumns = true;

        _adminSummaryLabel.Dock = DockStyle.Fill;
        _adminSummaryLabel.Font = new Font(Font.FontFamily, 11, FontStyle.Bold);
        _adminSummaryLabel.Padding = new Padding(8);

        layout.Controls.Add(Wrap("Смены", _adminShiftsGrid), 0, 1);
        layout.Controls.Add(Wrap("Чеки за период", _adminReceiptsGrid), 1, 1);
        layout.Controls.Add(Wrap("Журнал операций", _adminOperationsGrid), 0, 2);
        layout.Controls.Add(Wrap("Сводка", _adminSummaryLabel), 1, 2);

        tab.Controls.Add(layout);
        return tab;
    }

    private Control BuildAdminFilterPanel()
    {
        SetDefaultAdminDates();

        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(4),
            WrapContents = false
        };

        panel.Controls.Add(new Label
        {
            Text = "С даты",
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(4, 15, 4, 0)
        });
        ConfigureDatePicker(_adminDateFromPicker);
        panel.Controls.Add(_adminDateFromPicker);

        panel.Controls.Add(new Label
        {
            Text = "По дату",
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(12, 15, 4, 0)
        });
        ConfigureDatePicker(_adminDateToPicker);
        panel.Controls.Add(_adminDateToPicker);

        panel.Controls.Add(ActionButton("Применить фильтр", LoadAdminAsync));
        panel.Controls.Add(ActionButton("Сбросить", ResetAdminFilterAsync));

        return panel;
    }

    private static void ConfigureDatePicker(DateTimePicker picker)
    {
        picker.Format = DateTimePickerFormat.Custom;
        picker.CustomFormat = "dd.MM.yyyy";
        picker.Width = 130;
        picker.Margin = new Padding(4, 10, 4, 0);
    }

    private static Control Wrap(string text, Control child)
    {
        var group = new GroupBox { Text = text, Dock = DockStyle.Fill, Padding = new Padding(8) };
        group.Controls.Add(child);
        return group;
    }

    private async Task InitializeAsync()
    {
        await RefreshServerStatusAsync();
        await EnsureWorkstationAsync();
        await RefreshShiftAsync();
        if (_login.IsAdmin)
        {
            await LoadSyncAsync();
            await LoadAdminAsync();
        }
        else
        {
            await LoadCashierSyncNoticeAsync();
        }
    }

    private async Task RefreshAllAsync()
    {
        await RefreshServerStatusAsync();
        await RefreshShiftAsync();
        await LoadHistoryAsync();
        if (_login.IsAdmin)
        {
            await LoadSyncAsync();
            await LoadAdminAsync();
        }
        else
        {
            await LoadCashierSyncNoticeAsync();
        }
    }

    private async Task RefreshServerStatusAsync()
    {
        try
        {
            await _api.Sync.GetStatusAsync();
            var status = await _api.Receipt.GetCashDeskStatusAsync();

            _connectionLabel.Text = "Сервер: подключен";
            UpdateCashDeskModeView(status);
        }
        catch (ApiException)
        {
            _connectionLabel.Text = "Сервер: недоступен";
            _modeLabel.Text = "Режим: недоступен";
            _modeLabel.ForeColor = Color.DarkRed;
            throw;
        }
    }

    private void UpdateCashDeskModeView(CashDeskStatusDto status)
    {
        if (string.Equals(status.Mode, "Offline", StringComparison.OrdinalIgnoreCase))
        {
            _modeLabel.Text = "Режим: Offline";
            _modeLabel.ForeColor = Color.DarkOrange;
            SetStatus("Offline-режим: работаем по локальному кешу товаров");
            return;
        }

        _modeLabel.Text = "Режим: Online";
        _modeLabel.ForeColor = Color.DarkGreen;
    }

    private async Task EnsureWorkstationAsync()
    {
        _api.SetWorkstationCode(_config.Workstation.WorkstationCode, Environment.MachineName);
        var workstation = await _api.Workstation.EnsureAsync(_config.Workstation.WorkstationCode, Environment.MachineName);
        _workstationLabel.Text = $"Рабочее место: {workstation.WorkstationCode} ({(workstation.IsReady ? "готово" : "не готово")})";
        SetStatus("Рабочее место кассы проверено");
    }

    private async Task OpenShiftAsync()
    {
        _currentShift = await _api.Shift.OpenAsync();
        RefreshShiftView();
        SetStatus("Смена открыта");
    }

    private async Task RefreshShiftAsync()
    {
        try
        {
            _currentShift = await _api.Shift.CurrentAsync();
        }
        catch (ApiException ex) when (ex.StatusCode == 404)
        {
            _currentShift = null;
        }

        RefreshShiftView();
    }

    private async Task CloseShiftAsync()
    {
        var result = await _api.Shift.CloseAsync();
        _currentShift = null;
        ClearCurrentReceipt();
        RefreshShiftView();
        MessageBox.Show($"Смена закрыта. Чеков: {result.TotalReceipts}, сумма: {result.TotalAmount:0.00}", "Смена");
    }

    private async Task CreateDraftAsync()
    {
        if (!RequireOpenShift())
        {
            return;
        }

        if (!CanStartNewReceipt(_currentReceipt))
        {
            MessageBox.Show(
                "Сначала завершите или отмените текущий чек",
                "Новый чек",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        ClearCurrentReceipt();
        var response = await _api.Receipt.CreateDraftAsync();
        _currentReceipt = response.Receipt;
        RefreshReceiptView();
        SetStatus("Создан новый чек");
    }

    private async Task RecognizeBarcodeFromImageAsync()
    {
        if (!RequireReceipt())
        {
            return;
        }

        using var dialog = new OpenFileDialog
        {
            Title = "Выберите фото штрихкода",
            Filter = "Изображения|*.png;*.jpg;*.jpeg;*.bmp;*.gif|Все файлы|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            MessageBox.Show("Файл не выбран", "Штрихкод", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (!await _barcodeScannerClient.CheckConnectionAsync())
        {
            MessageBox.Show(
                "Сервис распознавания штрихкодов недоступен",
                "Штрихкод",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        var result = await _barcodeScannerClient.RecognizeFromImageAsync(dialog.FileName);
        var barcode = result.Barcode?.Trim();
        if (string.IsNullOrWhiteSpace(barcode))
        {
            MessageBox.Show("Штрихкод не найден на изображении", "Штрихкод", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        MessageBox.Show(
            $"Распознан штрихкод: {barcode}{Environment.NewLine}{result.Message}",
            "Штрихкод",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);

        ErpProductDto product;
        try
        {
            product = await _api.Receipt.GetProductByBarcodeAsync(barcode);
        }
        catch (ApiException ex) when (ex.StatusCode == 404)
        {
            MessageBox.Show(ex.Message, "Штрихкод", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var quantity = AskQuantityForRecognizedProduct(product, barcode);
        if (quantity is null)
        {
            MessageBox.Show("Товар не добавлен", "Чек", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _currentReceipt = await _api.Receipt.AddItemByBarcodeAsync(
            _currentReceipt!.LocalReceiptId,
            barcode,
            quantity.Value);
        RefreshReceiptView();

        MessageBox.Show(
            quantity.Value == 1m
                ? "Товар добавлен в чек"
                : "Товар добавлен как весовой",
            "Чек",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private async Task DeleteItemAsync()
    {
        if (!RequireReceipt())
        {
            return;
        }

        var item = GetSelectedReceiptItem();
        if (item is null)
        {
            MessageBox.Show("Выберите товар в таблице", "Чек", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _currentReceipt = await _api.Receipt.DeleteItemAsync(_currentReceipt!.LocalReceiptId, item.ProductId);
        RefreshReceiptView();
    }

    private ReceiptItemDto? GetSelectedReceiptItem()
    {
        if (_receiptItemsGrid.CurrentRow?.DataBoundItem is ReceiptItemDto item)
        {
            return item;
        }

        return _receiptItemsGrid.SelectedRows.Count > 0
            ? _receiptItemsGrid.SelectedRows[0].DataBoundItem as ReceiptItemDto
            : null;
    }

    private decimal? AskQuantityForRecognizedProduct(ErpProductDto product, string barcode)
    {
        var answer = MessageBox.Show(
            "Нужно взвесить товар?",
            "Добавление товара",
            MessageBoxButtons.YesNoCancel,
            MessageBoxIcon.Question);

        if (answer == DialogResult.Cancel)
        {
            return null;
        }

        if (answer == DialogResult.No)
        {
            return 1m;
        }

        var title = $"Штрихкод: {barcode}{Environment.NewLine}Товар: {product.Name}";
        using var form = new WeightProductForm(_scaleClient, title);
        return form.ShowDialog(this) == DialogResult.OK
            ? form.Weight
            : null;
    }

    private async Task CalculateAsync()
    {
        if (!RequireReceipt())
        {
            return;
        }

        SetStatus("Ожидаем обработку ERP и лояльности...");

        var response = await _api.Receipt.SendToErpAsync(_currentReceipt!.LocalReceiptId);

        _currentReceipt = response.Receipt;
        _lastDiscountAmount = CalculateDiscount(_currentReceipt);
        _lastSpentBonuses = 0m;
        _lastEarnedBonuses = 0m;
        LogClientInfo(
            $"Расчёт: endpoint=/api/cash/receipts/{_currentReceipt.LocalReceiptId}/send-to-erp, " +
            $"erpStatus={response.Status}, localStatus={_currentReceipt.Status}, erpReceiptId={_currentReceipt.ErpReceiptId}");
        RefreshReceiptView();

        if (IsReceiptStillWaiting(_currentReceipt.Status) || IsReceiptStillWaiting(response.Status))
        {
            SetStatus("Чек отправлен в ERP, ждём обработку лояльности");
            StartReceiptPolling(_currentReceipt.LocalReceiptId);
            return;
        }

        if (IsFailedReceiptStatus(_currentReceipt.Status))
        {
            ShowReceiptCalculationError(_currentReceipt, "Расчёт чека");
            return;
        }

        if (IsReadyForPayment(_currentReceipt))
        {
            SetStatus(_currentReceipt.IsOfflineCreated
                ? "ERP недоступна. Чек рассчитан без лояльности."
                : "Чек готов к оплате");
            _lastDiscountAmount = CalculateDiscount(_currentReceipt);
            if (_currentReceipt.IsOfflineCreated && !string.IsNullOrWhiteSpace(response.Message))
            {
                MessageBox.Show(
                    response.Message,
                    "Offline-режим",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            await ShowCalculationResultAndMaybePayAsync(_currentReceipt);
            return;
        }

        MessageBox.Show(
            "Сервер пока не вернул рассчитанный чек. Попробуйте немного позже.",
            "Расчёт чека",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private async Task RefreshCurrentReceiptStatusAsync()
    {
        if (!RequireReceipt())
        {
            return;
        }

        _currentReceipt = await _api.Receipt.GetAsync(_currentReceipt!.LocalReceiptId);
        _lastDiscountAmount = CalculateDiscount(_currentReceipt);
        _lastSpentBonuses = 0m;
        _lastEarnedBonuses = 0m;
        RefreshReceiptView();

        if (IsReadyForPayment(_currentReceipt))
        {
            StopReceiptPolling("чек готов к оплате");
            SetStatus("Расчёт завершён, можно переходить к оплате");
            await ShowCalculationResultAndMaybePayAsync(_currentReceipt);
            return;
        }

        if (IsFailedReceiptStatus(_currentReceipt.Status))
        {
            StopReceiptPolling("чек ушёл в ошибку");
            ShowReceiptCalculationError(_currentReceipt, "Статус чека");
            return;
        }

        if (IsReceiptStillWaiting(_currentReceipt.Status))
        {
            StartReceiptPolling(_currentReceipt.LocalReceiptId);
        }

        MessageBox.Show(
            "Чек ещё обрабатывается лояльностью.",
            "Статус чека",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
        SetStatus("Ожидаем обработку лояльности");
    }

    private void StartReceiptPolling(string localReceiptId)
    {
        if (_pollingReceiptId == localReceiptId && _receiptPollingTask is { IsCompleted: false })
        {
            return;
        }

        StopReceiptPolling("запущено новое ожидание");
        _pollingReceiptId = localReceiptId;
        _receiptPollingCts = new CancellationTokenSource();
        _receiptPollingTask = PollReceiptStatusAsync(localReceiptId, _receiptPollingCts.Token);

        LogClientInfo($"Запускаем ожидание ответа лояльности: localReceiptId={localReceiptId}");
        SetStatus("Чек отправлен в ERP, ждём обработку лояльности");
        RefreshReceiptView();
    }

    private void StopReceiptPolling(string reason)
    {
        var localReceiptId = _pollingReceiptId;
        var hasPolling = _receiptPollingCts is not null || !string.IsNullOrWhiteSpace(localReceiptId);

        if (_receiptPollingCts is not null && !_receiptPollingCts.IsCancellationRequested)
        {
            _receiptPollingCts.Cancel();
        }

        _receiptPollingCts?.Dispose();
        _receiptPollingCts = null;
        _receiptPollingTask = null;
        _pollingReceiptId = null;

        if (hasPolling)
        {
            LogClientInfo($"Ожидание остановлено: localReceiptId={localReceiptId ?? "-"}, reason={reason}");
        }
    }

    private async Task PollReceiptStatusAsync(string localReceiptId, CancellationToken cancellationToken)
    {
        var startedAt = DateTime.UtcNow;

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                if (DateTime.UtcNow - startedAt >= ReceiptPollingTimeout)
                {
                    LogClientInfo($"Ожидание завершилось по таймауту: localReceiptId={localReceiptId}");
                    StopReceiptPolling("таймаут");
                    MessageBox.Show(
                        "Сервер пока не вернул рассчитанный чек. Попробуйте немного позже.",
                        "Расчёт чека",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    SetStatus("Ожидание расчёта завершено по таймауту");
                    return;
                }

                await Task.Delay(ReceiptPollingInterval, cancellationToken);

                if (_currentReceipt?.LocalReceiptId != localReceiptId)
                {
                    StopReceiptPolling("чек закрыт или сменён");
                    return;
                }

                LocalReceiptDto receipt;
                try
                {
                    LogClientInfo($"Проверяем статус чека: localReceiptId={localReceiptId}, endpoint=/api/cash/receipts/{localReceiptId}");
                    receipt = await _api.Receipt.GetAsync(localReceiptId, cancellationToken);
                    LogClientInfo($"Получен статус чека: localReceiptId={localReceiptId}, Status={receipt.Status}");
                }
                catch (ApiException ex) when (!cancellationToken.IsCancellationRequested)
                {
                    LogClientError(ex);
                    SetStatus("Ждём обработку лояльности, сервер временно не ответил");
                    continue;
                }

                if (_currentReceipt?.LocalReceiptId != localReceiptId)
                {
                    StopReceiptPolling("чек закрыт или сменён");
                    return;
                }

                _currentReceipt = receipt;
                _lastDiscountAmount = CalculateDiscount(_currentReceipt);
                _lastSpentBonuses = 0m;
                _lastEarnedBonuses = 0m;
                RefreshReceiptView();

                if (IsReadyForPayment(receipt))
                {
                    LogClientInfo($"Чек готов к оплате, открываем итоги: localReceiptId={receipt.LocalReceiptId}, Status={receipt.Status}");
                    StopReceiptPolling("чек готов к оплате");
                    SetStatus("Расчёт завершён, можно переходить к оплате");
                    await ShowCalculationResultAndMaybePayAsync(receipt);
                    return;
                }

                if (IsFailedReceiptStatus(receipt.Status))
                {
                    StopReceiptPolling("чек ушёл в ошибку");
                    ShowReceiptCalculationError(receipt, "Расчёт чека");
                    return;
                }

                if (!IsReceiptStillWaiting(receipt.Status))
                {
                    StopReceiptPolling("получен финальный статус");
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            LogClientError(ex);
            StopReceiptPolling("ошибка ожидания");
        }
    }

    private async Task ShowCalculationResultAndMaybePayAsync(LocalReceiptDto receipt)
    {
        if (_calculationResultDialogOpen)
        {
            return;
        }

        _calculationResultDialogOpen = true;
        try
        {
            _currentReceipt = receipt;
            using var resultForm = new CalculationResultForm(receipt, BuildCalculationResult(receipt));
            if (resultForm.ShowDialog(this) == DialogResult.OK && resultForm.StartPaymentRequested)
            {
                await PayAsync();
            }
        }
        finally
        {
            _calculationResultDialogOpen = false;
        }
    }

    private void ShowReceiptCalculationError(LocalReceiptDto receipt, string title)
    {
        MessageBox.Show(
            string.IsNullOrWhiteSpace(receipt.LastSyncError)
                ? "Не удалось получить рассчитанный чек. Попробуйте повторить позже."
                : receipt.LastSyncError,
            title,
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
        SetStatus("Ошибка расчёта чека");
    }

    private async Task PayAsync()
    {
        if (!RequireReceipt())
        {
            return;
        }

        if (!CanOpenPayment(_currentReceipt))
        {
            var message = _currentReceipt?.Status is "WaitingForLoyalty" or "SentToErp"
                ? "Чек ещё обрабатывается лояльностью. Оплата пока недоступна."
                : "Чек ещё не готов к оплате";
            MessageBox.Show(message, "Оплата", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var form = new PaymentForm(_api, _currentReceipt!);
        if (form.ShowDialog(this) != DialogResult.OK)
        {
            _currentReceipt = form.UpdatedReceipt;
            RefreshReceiptView();
            return;
        }

        _currentReceipt = form.UpdatedReceipt;
        RefreshReceiptView();

        if (form.IsConfirmed)
        {
            await ShowSaleCompletedAsync(form.ConfirmResponse);
        }
    }

    private async Task ConfirmPaidAsync()
    {
        if (!RequireReceipt())
        {
            return;
        }

        var response = await _api.Receipt.ConfirmPaidAsync(_currentReceipt!.LocalReceiptId);
        _currentReceipt = response.Receipt;
        RefreshReceiptView();

        if (!string.IsNullOrWhiteSpace(response.Message))
        {
            MessageBox.Show(response.Message, "Подтверждение", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }


    private async Task FiscalizeAsync(bool showMessage)
    {
        if (!RequireReceipt())
        {
            return;
        }

        var response = await _api.Fiscal.FiscalizeAsync(_currentReceipt!.LocalReceiptId);
        _currentReceipt = response.Receipt;
        RefreshReceiptView();
        if (showMessage)
        {
            MessageBox.Show(
                $"ФН: {response.FiscalNumber}{Environment.NewLine}ФД: {response.FiscalDocumentNumber}{Environment.NewLine}ФП: {response.FiscalSign}",
                "Фискализация",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
    }

    private async Task PrintReceiptAsync()
    {
        if (!RequireReceipt())
        {
            return;
        }

        if (!CanPrintReceipt(_currentReceipt))
        {
            MessageBox.Show("Печать доступна только после оплаты", "Печать", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var response = await _api.Fiscal.PrintAsync(_currentReceipt!.LocalReceiptId);
        ShowPdfPrinterWarningIfNeeded();
        await _printerService.PrintReceiptAsync(
            ReceiptPrintModelFactory.FromReceipt(_currentReceipt),
            _printerSettings.GetPrinterName(),
            CancellationToken.None);

        MessageBox.Show("Чек отправлен в очередь печати", "Печать", MessageBoxButtons.OK, MessageBoxIcon.Information);

        using var form = new ReceiptPrintForm("Кассовый чек", response.ReceiptText);
        form.ShowDialog(this);
    }

    private async Task PrintInvoiceAsync()
    {
        if (!RequireReceipt())
        {
            return;
        }

        var invoice = await _api.Invoice.CreateFromReceiptAsync(_currentReceipt!.LocalReceiptId);
        var print = await _api.Invoice.PrintAsync(invoice.Invoice.InvoiceNumber);
        ShowPdfPrinterWarningIfNeeded();
        await _printerService.PrintInvoiceAsync(
            new InvoicePrintModel
            {
                InvoiceNumber = invoice.Invoice.InvoiceNumber,
                InvoiceText = print.InvoiceText
            },
            _printerSettings.GetPrinterName(),
            CancellationToken.None);

        MessageBox.Show("Накладная отправлена в очередь печати", "Печать", MessageBoxButtons.OK, MessageBoxIcon.Information);

        using var form = new InvoicePrintForm(print.InvoiceText);
        form.ShowDialog(this);
    }

    private void ShowPdfPrinterWarningIfNeeded()
    {
        var warning = WindowsReceiptPrinterService.GetPrinterWarning(_printerSettings.GetPrinterNameForWarning());
        if (!string.IsNullOrWhiteSpace(warning))
        {
            MessageBox.Show(warning, "Печать", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private async Task ShowSaleCompletedAsync(ConfirmReceiptResponse? confirmResponse)
    {
        if (!RequireReceipt())
        {
            return;
        }

        using var form = new SaleCompletedForm(
            _api,
            _currentReceipt!,
            confirmResponse,
            _printerService,
            _printerSettings);
        form.ShowDialog(this);

        var shouldCreateNewReceipt = form.SelectedAction == SaleCompletedAction.NewReceipt;
        ClearCurrentReceipt();

        if (shouldCreateNewReceipt)
        {
            await CreateDraftAsync();
        }
        else
        {
            SetStatus("Можно создать новый чек");
        }
    }

    private async Task CancelReceiptAsync()
    {
        if (!RequireReceipt())
        {
            return;
        }

        if (MessageBox.Show(
                "Отменить текущий чек?",
                "Отмена чека",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        var response = await _api.Receipt.CancelAsync(_currentReceipt!.LocalReceiptId);
        ClearCurrentReceipt();
        MessageBox.Show(response.Message, "Отмена чека", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task LoadHistoryAsync()
    {
        var receipts = await _api.Receipt.GetCurrentShiftReceiptsAsync();
        _historyGrid.DataSource = receipts;
    }

    private async Task OpenSelectedHistoryReceiptAsync()
    {
        if (_historyGrid.CurrentRow?.DataBoundItem is not ReceiptHistoryItemDto item)
        {
            return;
        }

        var receipt = await _api.Receipt.GetAsync(item.LocalReceiptId);
        using var form = new ReceiptDetailsForm(receipt, _printerService, _printerSettings);
        form.ShowDialog(this);
    }

    private async Task LoadSyncAsync()
    {
        var status = await _api.Sync.GetStatusAsync();
        UpdateCashierSyncNotice(status);
        _syncStatusLabel.Text = status.HasProblems
            ? $"Есть чеки, которые ещё не отправлены в ERP. Pending: {status.PendingCount}, Failed: {status.FailedCount}"
            : $"Синхронизация в порядке. Completed: {status.CompletedCount}";
        _syncStatusLabel.ForeColor = status.HasProblems ? Color.DarkRed : Color.DarkGreen;
        _syncQueueGrid.DataSource = (await _api.Sync.GetQueueAsync())
            .Select(x => new SyncQueueDisplayItem(
                x.Id,
                x.LocalReceiptId,
                TranslateSyncOperationType(x.OperationType),
                TranslateSyncQueueStatus(x.Status),
                x.TryCount,
                x.LastError,
                x.CreatedAt,
                x.LastTryAt,
                x.CompletedAt))
            .ToList();
    }

    private async Task LoadCashierSyncNoticeAsync()
    {
        var status = await _api.Sync.GetStatusAsync();
        UpdateCashierSyncNotice(status);
    }

    private void UpdateCashierSyncNotice(SyncStatusDto status)
    {
        _cashierSyncNoticeLabel.Text = !_login.IsAdmin && status.HasProblems
            ? "Есть чеки, которые будут отправлены позже"
            : string.Empty;
    }

    private async Task ProcessSyncAsync()
    {
        var result = await _api.Sync.ProcessAsync();
        await LoadSyncAsync();
        MessageBox.Show(
            $"Обработано: {result.ProcessedCount}, успешно: {result.CompletedCount}, ошибок: {result.FailedCount}",
            "Синхронизация");
    }

    private async Task RetrySelectedSyncAsync()
    {
        if (_syncQueueGrid.CurrentRow?.DataBoundItem is not SyncQueueDisplayItem item)
        {
            MessageBox.Show("Выберите запись очереди.", "Синхронизация", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        await _api.Sync.RetryAsync(item.Id);
        await LoadSyncAsync();
    }

    private async Task LoadAdminAsync()
    {
        if (!TryGetAdminPeriod(out var dateFrom, out var dateTo))
        {
            return;
        }

        _adminShiftsGrid.DataSource = await _api.Admin.GetShiftsAsync(dateFrom, dateTo);
        _adminReceiptsGrid.DataSource = await _api.Admin.GetReceiptsAsync(dateFrom, dateTo);
        _adminOperationsGrid.DataSource = await _api.Admin.GetOperationsAsync(dateFrom, dateTo);
        var summary = await _api.Admin.GetSummaryAsync(dateFrom, dateTo);
        _adminSummaryLabel.Text =
            $"Смен всего: {summary.TotalShifts}, открыто: {summary.OpenedShifts}, закрыто: {summary.ClosedShifts}{Environment.NewLine}" +
            $"Чеков: {summary.TotalReceipts}, сумма: {summary.TotalAmount:0.00}{Environment.NewLine}" +
            $"Фискализировано: {summary.FiscalizedReceipts}, накладных: {summary.InvoicesCreated}{Environment.NewLine}" +
            $"Синхронизация: ждут {summary.SyncPendingCount}, ошибок {summary.SyncFailedCount}{Environment.NewLine}" +
            $"Операций в журнале: {summary.OperationsCount}";
    }

    private async Task ResetAdminFilterAsync()
    {
        SetDefaultAdminDates();
        await LoadAdminAsync();
    }

    private void SetDefaultAdminDates()
    {
        var today = DateTime.Today;
        _adminDateFromPicker.Value = today;
        _adminDateToPicker.Value = today;
    }

    private bool TryGetAdminPeriod(out DateTime dateFrom, out DateTime dateTo)
    {
        dateFrom = _adminDateFromPicker.Value.Date;
        dateTo = _adminDateToPicker.Value.Date.AddDays(1).AddTicks(-1);

        if (dateFrom <= dateTo)
        {
            return true;
        }

        MessageBox.Show(
            "Дата начала не может быть больше даты окончания",
            "Фильтр админки",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
        return false;
    }

    private async Task OpenSelectedAdminShiftAsync()
    {
        if (_adminShiftsGrid.CurrentRow?.DataBoundItem is not AdminShiftDto shift)
        {
            return;
        }

        var details = await _api.Admin.GetShiftDetailsAsync(shift.ShiftId);
        _adminOperationsGrid.DataSource = details.LastOperations;
        _adminReceiptsGrid.DataSource = details.Receipts;
        MessageBox.Show(
            $"Смена: {details.Shift.ShiftId}{Environment.NewLine}Чеков: {details.Receipts.Count}{Environment.NewLine}Накладных: {details.Invoices.Count}{Environment.NewLine}Ошибок синхронизации: {details.SyncFailedCount}",
            "Детали смены");
    }

    private async Task OpenSelectedAdminReceiptAsync()
    {
        if (_adminReceiptsGrid.CurrentRow?.DataBoundItem is not AdminReceiptDto receipt)
        {
            return;
        }

        var details = await _api.Admin.GetReceiptDetailsAsync(receipt.LocalReceiptId);
        _adminOperationsGrid.DataSource = details.Operations;
        MessageBox.Show(
            $"Чек: {details.Receipt.LocalReceiptId}{Environment.NewLine}Статус: {details.Receipt.Status}{Environment.NewLine}Итого: {details.Receipt.FinalAmount:0.00}{Environment.NewLine}Позиции: {details.Receipt.Items.Count}",
            "Детали чека");
    }

    private bool RequireOpenShift()
    {
        if (_currentShift?.Status == "Open")
        {
            return true;
        }

        MessageBox.Show("Сначала нужно открыть смену", "Смена", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    private bool RequireReceipt()
    {
        if (_currentReceipt is not null)
        {
            return true;
        }

        MessageBox.Show("Сначала создайте чек.", "Чек", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    private static bool CanStartNewReceipt(LocalReceiptDto? receipt)
    {
        return receipt is null
            || receipt.Status is "CompletedOffline" or "Confirmed" or "Fiscalized" or "RolledBack" or "Cancelled" or "Synced" or "PaymentCancelled";
    }

    private static bool CanOpenPayment(LocalReceiptDto? receipt)
    {
        return receipt?.Status is "ReadyForPayment" or "PartiallyPaid";
    }

    private static bool CanPrintReceipt(LocalReceiptDto? receipt)
    {
        return receipt?.Status is "Paid" or "CompletedOffline" or "Confirmed" or "Fiscalized" or "Synced";
    }

    private static bool IsReadyForPayment(LocalReceiptDto? receipt)
    {
        return IsReceiptReadyForPayment(receipt?.Status);
    }

    private static bool IsReceiptReadyForPayment(string? status)
    {
        return status is "ReadyForPayment" or "Calculated" or "LoyaltyCalculated" or "Ready";
    }

    private static bool IsReceiptStillWaiting(string? status)
    {
        return status is "WaitingForLoyalty" or "SentToErp" or "CalculationRequested" or "SyncPending" or "Processing";
    }

    private static bool IsFailedReceiptStatus(string? status)
    {
        return status is "Failed" or "Error" or "LoyaltyFailed";
    }

    private static CalculateReceiptResult BuildCalculationResult(LocalReceiptDto receipt)
    {
        return new CalculateReceiptResult
        {
            ReceiptId = receipt.ErpReceiptId,
            Status = receipt.Status,
            FinalAmount = receipt.FinalAmount,
            DiscountAmount = CalculateDiscount(receipt),
            SpentBonuses = 0m,
            EarnedBonuses = 0m,
            TerminalInfo = new TerminalInfoDto
            {
                Message = receipt.IsOfflineCreated
                    ? "ERP недоступна. Чек рассчитан без лояльности и будет синхронизирован позже."
                    : "Расчёт завершён, можно переходить к оплате"
            }
        };
    }

    private static decimal CalculateDiscount(LocalReceiptDto? receipt)
    {
        if (receipt is null)
        {
            return 0m;
        }

        return Math.Max(0m, receipt.InitialAmount - receipt.FinalAmount);
    }

    private void ClearCurrentReceipt()
    {
        StopReceiptPolling("чек закрыт или сменён");
        _currentReceipt = null;
        _lastDiscountAmount = 0m;
        _lastSpentBonuses = 0m;
        _lastEarnedBonuses = 0m;

        RefreshReceiptView();
    }

    private void RefreshShiftView()
    {
        _shiftLabel.Text = _currentShift is null
            ? "Смена: не открыта"
            : $"Смена: {_currentShift.Status} ({_currentShift.ShiftId[..Math.Min(8, _currentShift.ShiftId.Length)]})";
    }

    private void RefreshReceiptView()
    {
        _receiptItemsGrid.DataSource = _currentReceipt?.Items.ToList() ?? new List<ReceiptItemDto>();
        ConfigureReceiptGridColumns();
        UpdateTotals();
        UpdateActionButtons();
    }

    private void UpdateTotals()
    {
        var finalAmount = _currentReceipt?.FinalAmount ?? 0m;
        var paidAmount = _currentReceipt?.PaidAmount ?? 0m;
        var remainingAmount = Math.Max(0m, finalAmount - paidAmount);
        _initialAmountLabel.Text = $"Сумма до скидок: {_currentReceipt?.InitialAmount ?? 0:0.00}";
        _discountAmountLabel.Text = $"Скидка: {_lastDiscountAmount:0.00}";
        _spentBonusesLabel.Text = $"Бонусы списаны: {_lastSpentBonuses:0.00}";
        _earnedBonusesLabel.Text = $"Бонусы начислятся: {_lastEarnedBonuses:0.00}";
        _finalAmountLabel.Text = $"Итого: {finalAmount:0.00}";
        _paidAmountLabel.Text = $"Оплачено: {paidAmount:0.00}";
        _remainingAmountLabel.Text = $"Осталось: {remainingAmount:0.00}";
        _receiptStatusLabel.Text = $"Статус: {TranslateReceiptStatus(_currentReceipt?.Status)}";
        _fiscalStatusLabel.Text = $"Фискализация: {TranslateFiscalStatus(_currentReceipt?.FiscalStatus)}";
        _paymentLabel.Text = $"Способ оплаты: {TranslatePaymentType(_currentReceipt?.PaymentType)}";
    }

    private void UpdateActionButtons()
    {
        var status = _currentReceipt?.Status;
        var hasReceipt = _currentReceipt is not null;
        var isDraft = status == "Draft";
        var isReadyForPayment = IsReceiptReadyForPayment(status) || status == "PartiallyPaid";
        var isFinished = status is "CompletedOffline" or "Confirmed" or "Fiscalized" or "RolledBack" or "Cancelled" or "Synced" or "PaymentCancelled";
        var hasItems = _currentReceipt?.Items.Count > 0;

        SetEnabled(_newReceiptButton, !hasReceipt || isFinished);
        SetEnabled(_recognizeBarcodeButton, isDraft);
        SetEnabled(_deleteItemButton, isDraft);
        SetEnabled(_calculateButton, isDraft && hasItems);
        SetEnabled(_refreshReceiptStatusButton, status is "SentToErp" or "WaitingForLoyalty" or "ReadyForPayment" or "Failed");
        SetEnabled(_payButton, isReadyForPayment);
        SetEnabled(_cancelReceiptButton, isDraft || isReadyForPayment);
    }

    private static void SetEnabled(Button? button, bool enabled)
    {
        if (button is not null)
        {
            button.Enabled = enabled;
        }
    }

    private void ConfigureReceiptGridColumns()
    {
        if (_receiptItemsGrid.Columns.Count == 0)
        {
            return;
        }

        SetColumnHeader("ProductId", "ID товара");
        SetColumnHeader("ProductName", "Товар");
        SetColumnHeader("Barcode", "Штрихкод");
        SetColumnHeader("Quantity", "Количество");
        SetColumnHeader("Price", "Цена");
        SetColumnHeader("LineTotal", "Сумма");
    }

    private void SetColumnHeader(string name, string header)
    {
        if (_receiptItemsGrid.Columns.Contains(name))
        {
            _receiptItemsGrid.Columns[name].HeaderText = header;
        }
    }

    private static string TranslateReceiptStatus(string? status)
    {
        return status switch
        {
            "Draft" => "Черновик",
            "Created" => "Создан",
            "SentToErp" => "Отправлен в ERP",
            "WaitingForLoyalty" => "Ждём лояльность",
            "ReadyForPayment" => "Готов к оплате",
            "PaymentInProgress" => "Идёт оплата",
            "PartiallyPaid" => "Частично оплачен",
            "Paid" => "Оплачен",
            "CompletedOffline" => "Продажа завершена локально",
            "PaymentCancelled" => "Оплата отменена",
            "Confirmed" => "Подтверждён",
            "Fiscalized" => "Фискализирован",
            "RolledBack" => "Отменён",
            "Cancelled" => "Отменён",
            "SyncPending" => "Ждёт отправки",
            "SyncFailed" => "Ошибка отправки",
            "Synced" => "Отправлен",
            "Failed" => "Ошибка обработки",
            _ => "Нет чека"
        };
    }

    private static string TranslateSyncQueueStatus(string? status)
    {
        return status switch
        {
            "Pending" => "Ожидает отправки",
            "Processing" => "Отправляется",
            "Completed" => "Синхронизировано",
            "Synced" => "Синхронизировано",
            "Failed" => "Ошибка, будет повтор",
            "Ignored" => "Пропущено",
            "Conflict" => "Конфликт",
            _ => status ?? "-"
        };
    }

    private static string TranslateSyncOperationType(string? operationType)
    {
        return operationType switch
        {
            "SubmitOfflineReceipt" => "Отправка offline-чека в ERP",
            "ConfirmReceipt" => "Подтверждение оплаты в ERP",
            "RollbackReceipt" => "Откат чека в ERP",
            _ => operationType ?? "-"
        };
    }

    private static string TranslateFiscalStatus(string? status)
    {
        return status switch
        {
            "NotFiscalized" => "Не фискализирован",
            "Fiscalized" => "Фискализирован",
            "FiscalizationFailed" => "Ошибка фискализации",
            _ => "-"
        };
    }

    private static string TranslatePaymentType(string? paymentType)
    {
        return paymentType switch
        {
            "Cash" => "Наличные",
            "Card" => "Карта",
            "GiftCertificate" => "Сертификат",
            "Mixed" => "Смешанная оплата",
            _ => "-"
        };
    }

    private async Task TryAsync(Func<Task> action)
    {
        try
        {
            UseWaitCursor = true;
            await action();
            if (_connectionLabel.Text.Contains("недоступен", StringComparison.OrdinalIgnoreCase))
            {
                _connectionLabel.Text = "Сервер: подключен";
            }
        }
        catch (ApiException ex)
        {
            LogClientError(ex);
            _connectionLabel.Text = ex.Message.Contains("Сервер кассы", StringComparison.OrdinalIgnoreCase)
                ? "Сервер: недоступен"
                : _connectionLabel.Text;
            MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (BarcodeScannerException ex)
        {
            LogClientError(ex);
            MessageBox.Show(ex.Message, "Штрихкод", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (InvalidOperationException ex)
        {
            LogClientError(ex);
            MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            LogClientError(ex);
            MessageBox.Show("Не удалось выполнить действие. Подробности выведены в Debug.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private static void LogClientError(Exception exception)
    {
        var endpoint = exception is ApiException apiException
            ? apiException.Endpoint ?? "-"
            : "-";
        var responseBody = exception is ApiException apiExceptionWithBody
            ? apiExceptionWithBody.ResponseBody ?? "-"
            : "-";
        var statusCode = exception is ApiException apiExceptionWithStatus
            ? apiExceptionWithStatus.StatusCode?.ToString() ?? "запрос не отправлен"
            : "-";

        var text =
            $"Ошибка в WinForms клиенте.{Environment.NewLine}" +
            $"Endpoint: {endpoint}{Environment.NewLine}" +
            $"HTTP status: {statusCode}{Environment.NewLine}" +
            $"Message: {exception.Message}{Environment.NewLine}" +
            $"Response body: {responseBody}{Environment.NewLine}" +
            $"Stack trace: {exception.StackTrace ?? exception.InnerException?.StackTrace ?? "-"}";

        Debug.WriteLine(text);
        Console.WriteLine(text);
    }

    private static void LogClientInfo(string message)
    {
        Debug.WriteLine(message);
        Console.WriteLine(message);
    }

    private void SetStatus(string text)
    {
        _statusText.Text = text;
    }

    private sealed record SyncQueueDisplayItem(
        int Id,
        string LocalReceiptId,
        string OperationType,
        string Status,
        int TryCount,
        string? LastError,
        DateTime CreatedAt,
        DateTime? LastTryAt,
        DateTime? CompletedAt);
}
