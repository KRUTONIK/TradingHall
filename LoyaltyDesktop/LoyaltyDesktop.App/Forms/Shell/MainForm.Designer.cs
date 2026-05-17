namespace LoyaltyDesktop.App.Forms.Shell;

partial class MainForm
{
    private System.ComponentModel.IContainer? components = null;
    private TabControl tabControlMain = null!;
    private TabPage tabPagePurchase = null!;
    private TabPage tabPageCustomers = null!;
    private TabPage tabPageReports = null!;
    private TabPage tabPageOffers = null!;
    private Label labelCurrentRole = null!;
    private Button buttonSwitchUser = null!;

    private TextBox textBoxPurchaseCustomerPhone = null!;
    private Button buttonSearchCustomer = null!;
    private Label labelPurchaseCustomerInfo = null!;
    private Label labelIncomingPurchase = null!;
    private Label labelQueueStatus = null!;
    private DataGridView dataGridViewReceiptItems = null!;
    private TextBox textBoxDeviceCode = null!;
    private NumericUpDown numericRequestedBonuses = null!;
    private TextBox textBoxCouponCode = null!;
    private Button buttonCalculate = null!;
    private Button buttonConfirm = null!;
    private Button buttonRollback = null!;
    private TextBox textBoxTerminal = null!;
    private TextBox textBoxOperationResult = null!;
    private Label labelCurrentReceipt = null!;
    private TextBox textBoxWorkstation = null!;
    private Button buttonEnsureWorkstation = null!;
    private Label labelWorkstationStatus = null!;

    private TextBox textBoxOpsCustomerPhone = null!;
    private Button buttonOpsSearchCustomer = null!;
    private Label labelOpsCustomerInfo = null!;
    private Button buttonOpenRegistration = null!;
    private Button buttonOpenRecovery = null!;
    private Button buttonOpenManualOperations = null!;
    private Button buttonOpenHistory = null!;
    private TextBox textBoxOpsSummary = null!;

    private DateTimePicker dateTimeReportFrom = null!;
    private DateTimePicker dateTimeReportTo = null!;
    private DataGridView dataGridViewReports = null!;
    private Button buttonRefreshReport = null!;
    private Button buttonExportReport = null!;
    private TextBox textBoxReportsStatus = null!;

    private DataGridView dataGridViewActiveOffers = null!;
    private DataGridView dataGridViewInactiveOffers = null!;
    private Button buttonRefreshOfferCatalog = null!;
    private Button buttonOpenOfferEditor = null!;
    private Button buttonEditSelectedOffer = null!;
    private Button buttonDeleteSelectedOffer = null!;
    private TextBox textBoxOffersStatus = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components is not null) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        tabControlMain = new TabControl();
        tabPagePurchase = new TabPage();
        tabPageCustomers = new TabPage();
        tabPageReports = new TabPage();
        tabPageOffers = new TabPage();
        labelCurrentRole = new Label();
        buttonSwitchUser = new Button();
        textBoxPurchaseCustomerPhone = new TextBox();
        buttonSearchCustomer = new Button();
        labelPurchaseCustomerInfo = new Label();
        labelIncomingPurchase = new Label();
        labelQueueStatus = new Label();
        dataGridViewReceiptItems = new DataGridView();
        textBoxDeviceCode = new TextBox();
        numericRequestedBonuses = new NumericUpDown();
        textBoxCouponCode = new TextBox();
        buttonCalculate = new Button();
        buttonConfirm = new Button();
        buttonRollback = new Button();
        textBoxTerminal = new TextBox();
        textBoxOperationResult = new TextBox();
        labelCurrentReceipt = new Label();
        textBoxWorkstation = new TextBox();
        buttonEnsureWorkstation = new Button();
        labelWorkstationStatus = new Label();
        textBoxOpsCustomerPhone = new TextBox();
        buttonOpsSearchCustomer = new Button();
        labelOpsCustomerInfo = new Label();
        buttonOpenRegistration = new Button();
        buttonOpenRecovery = new Button();
        buttonOpenManualOperations = new Button();
        buttonOpenHistory = new Button();
        textBoxOpsSummary = new TextBox();
        dateTimeReportFrom = new DateTimePicker();
        dateTimeReportTo = new DateTimePicker();
        dataGridViewReports = new DataGridView();
        buttonRefreshReport = new Button();
        buttonExportReport = new Button();
        textBoxReportsStatus = new TextBox();
        dataGridViewActiveOffers = new DataGridView();
        dataGridViewInactiveOffers = new DataGridView();
        buttonRefreshOfferCatalog = new Button();
        buttonOpenOfferEditor = new Button();
        buttonEditSelectedOffer = new Button();
        buttonDeleteSelectedOffer = new Button();
        textBoxOffersStatus = new TextBox();
        ((System.ComponentModel.ISupportInitialize)dataGridViewReceiptItems).BeginInit();
        ((System.ComponentModel.ISupportInitialize)numericRequestedBonuses).BeginInit();
        ((System.ComponentModel.ISupportInitialize)dataGridViewReports).BeginInit();
        ((System.ComponentModel.ISupportInitialize)dataGridViewActiveOffers).BeginInit();
        ((System.ComponentModel.ISupportInitialize)dataGridViewInactiveOffers).BeginInit();
        SuspendLayout();

        labelCurrentRole.Location = new Point(12, 10);
        labelCurrentRole.Size = new Size(950, 20);
        Controls.Add(labelCurrentRole);

        buttonSwitchUser.Location = new Point(1040, 6);
        buttonSwitchUser.Size = new Size(125, 28);
        buttonSwitchUser.Text = "Сменить пользователя";
        buttonSwitchUser.Click += buttonSwitchUser_Click;
        Controls.Add(buttonSwitchUser);

        tabControlMain.Location = new Point(12, 40);
        tabControlMain.Size = new Size(1155, 730);
        tabControlMain.Controls.Add(tabPagePurchase);
        tabControlMain.Controls.Add(tabPageCustomers);
        tabControlMain.Controls.Add(tabPageReports);
        tabControlMain.Controls.Add(tabPageOffers);
        Controls.Add(tabControlMain);

        tabPagePurchase.Name = "tabPagePurchase";
        tabPagePurchase.Text = "Проведение покупок";
        tabPagePurchase.Padding = new Padding(6);
        tabPageCustomers.Name = "tabPageCustomers";
        tabPageCustomers.Text = "Клиенты и операции";
        tabPageCustomers.Padding = new Padding(6);
        tabPageReports.Name = "tabPageReports";
        tabPageReports.Text = "Отчёты";
        tabPageReports.Padding = new Padding(6);
        tabPageOffers.Name = "tabPageOffers";
        tabPageOffers.Text = "Акции и купоны";
        tabPageOffers.Padding = new Padding(6);

        // Purchase tab
        tabPagePurchase.Controls.Add(new Label { Text = "Телефон клиента", Location = new Point(12, 16), AutoSize = true });
        textBoxPurchaseCustomerPhone.Location = new Point(12, 36); textBoxPurchaseCustomerPhone.Size = new Size(180, 23); tabPagePurchase.Controls.Add(textBoxPurchaseCustomerPhone);
        buttonSearchCustomer.Location = new Point(200, 35); buttonSearchCustomer.Size = new Size(130, 25); buttonSearchCustomer.Text = "Выбрать клиента"; buttonSearchCustomer.Click += buttonSearchCustomer_Click; tabPagePurchase.Controls.Add(buttonSearchCustomer);
        tabPagePurchase.Controls.Add(new Label { Text = "Рабочее место", Location = new Point(885, 16), AutoSize = true });
        textBoxWorkstation.Location = new Point(885, 36); textBoxWorkstation.Size = new Size(110, 23); tabPagePurchase.Controls.Add(textBoxWorkstation);
        buttonEnsureWorkstation.Location = new Point(1005, 35); buttonEnsureWorkstation.Size = new Size(130, 25); buttonEnsureWorkstation.Text = "Переподключить"; buttonEnsureWorkstation.Click += buttonEnsureWorkstation_Click; tabPagePurchase.Controls.Add(buttonEnsureWorkstation);
        labelPurchaseCustomerInfo.Location = new Point(12, 75); labelPurchaseCustomerInfo.Size = new Size(580, 20); tabPagePurchase.Controls.Add(labelPurchaseCustomerInfo);
        labelWorkstationStatus.Location = new Point(600, 75); labelWorkstationStatus.Size = new Size(535, 20); tabPagePurchase.Controls.Add(labelWorkstationStatus);
        labelQueueStatus.Location = new Point(12, 100); labelQueueStatus.Size = new Size(1123, 20); tabPagePurchase.Controls.Add(labelQueueStatus);
        labelIncomingPurchase.Location = new Point(12, 125); labelIncomingPurchase.Size = new Size(1123, 22); tabPagePurchase.Controls.Add(labelIncomingPurchase);
        dataGridViewReceiptItems.Location = new Point(12, 155); dataGridViewReceiptItems.Size = new Size(560, 220); dataGridViewReceiptItems.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; dataGridViewReceiptItems.ReadOnly = true; tabPagePurchase.Controls.Add(dataGridViewReceiptItems);
        tabPagePurchase.Controls.Add(new Label { Text = "Код устройства", Location = new Point(590, 155), AutoSize = true });
        textBoxDeviceCode.Location = new Point(590, 175); textBoxDeviceCode.Size = new Size(180, 23); textBoxDeviceCode.ReadOnly = true; tabPagePurchase.Controls.Add(textBoxDeviceCode);
        tabPagePurchase.Controls.Add(new Label { Text = "Код купона", Location = new Point(590, 210), AutoSize = true });
        textBoxCouponCode.Location = new Point(590, 230); textBoxCouponCode.Size = new Size(180, 23); tabPagePurchase.Controls.Add(textBoxCouponCode);
        tabPagePurchase.Controls.Add(new Label { Text = "Списать бонусов", Location = new Point(590, 265), AutoSize = true });
        numericRequestedBonuses.Location = new Point(590, 285); numericRequestedBonuses.DecimalPlaces = 2; numericRequestedBonuses.Maximum = 100000; tabPagePurchase.Controls.Add(numericRequestedBonuses);
        buttonCalculate.Location = new Point(590, 325); buttonCalculate.Size = new Size(260, 30); buttonCalculate.Text = "Рассчитать и отправить на кассу"; buttonCalculate.Click += buttonCalculate_Click; tabPagePurchase.Controls.Add(buttonCalculate);
        buttonConfirm.Location = new Point(860, 325); buttonConfirm.Size = new Size(130, 30); buttonConfirm.Text = "Скрыто"; buttonConfirm.Visible = false; buttonConfirm.Click += buttonConfirm_Click; tabPagePurchase.Controls.Add(buttonConfirm);
        buttonRollback.Location = new Point(1000, 325); buttonRollback.Size = new Size(130, 30); buttonRollback.Text = "Скрыто"; buttonRollback.Visible = false; buttonRollback.Click += buttonRollback_Click; tabPagePurchase.Controls.Add(buttonRollback);
        labelCurrentReceipt.Location = new Point(590, 365); labelCurrentReceipt.Size = new Size(545, 20); tabPagePurchase.Controls.Add(labelCurrentReceipt);
        tabPagePurchase.Controls.Add(new Label { Text = "Информация на терминал покупателя", Location = new Point(12, 390), AutoSize = true });
        textBoxTerminal.Location = new Point(12, 410); textBoxTerminal.Size = new Size(560, 285); textBoxTerminal.Multiline = true; textBoxTerminal.ReadOnly = true; textBoxTerminal.ScrollBars = ScrollBars.Vertical; tabPagePurchase.Controls.Add(textBoxTerminal);
        tabPagePurchase.Controls.Add(new Label { Text = "Результат расчёта / статусы ERP", Location = new Point(590, 390), AutoSize = true });
        textBoxOperationResult.Location = new Point(590, 410); textBoxOperationResult.Size = new Size(545, 285); textBoxOperationResult.Multiline = true; textBoxOperationResult.ReadOnly = true; textBoxOperationResult.ScrollBars = ScrollBars.Vertical; tabPagePurchase.Controls.Add(textBoxOperationResult);

        // Customer tab
        tabPageCustomers.Controls.Add(new Label { Text = "Телефон клиента", Location = new Point(12, 16), AutoSize = true });
        textBoxOpsCustomerPhone.Location = new Point(12, 36); textBoxOpsCustomerPhone.Size = new Size(180, 23); tabPageCustomers.Controls.Add(textBoxOpsCustomerPhone);
        buttonOpsSearchCustomer.Location = new Point(200, 35); buttonOpsSearchCustomer.Size = new Size(140, 25); buttonOpsSearchCustomer.Text = "Найти клиента"; buttonOpsSearchCustomer.Click += buttonOpsSearchCustomer_Click; tabPageCustomers.Controls.Add(buttonOpsSearchCustomer);
        buttonOpenRegistration.Location = new Point(12, 80); buttonOpenRegistration.Size = new Size(170, 30); buttonOpenRegistration.Text = "Регистрация клиента"; buttonOpenRegistration.Click += buttonOpenRegistration_Click; tabPageCustomers.Controls.Add(buttonOpenRegistration);
        buttonOpenRecovery.Location = new Point(192, 80); buttonOpenRecovery.Size = new Size(170, 30); buttonOpenRecovery.Text = "Смена номера / карта"; buttonOpenRecovery.Click += buttonOpenRecovery_Click; tabPageCustomers.Controls.Add(buttonOpenRecovery);
        buttonOpenManualOperations.Location = new Point(372, 80); buttonOpenManualOperations.Size = new Size(190, 30); buttonOpenManualOperations.Text = "Ручная корректировка"; buttonOpenManualOperations.Click += buttonOpenManualOperations_Click; tabPageCustomers.Controls.Add(buttonOpenManualOperations);
        buttonOpenHistory.Location = new Point(572, 80); buttonOpenHistory.Size = new Size(170, 30); buttonOpenHistory.Text = "История начислений"; buttonOpenHistory.Click += buttonOpenHistory_Click; tabPageCustomers.Controls.Add(buttonOpenHistory);
        labelOpsCustomerInfo.Location = new Point(12, 125); labelOpsCustomerInfo.Size = new Size(1120, 22); tabPageCustomers.Controls.Add(labelOpsCustomerInfo);
        textBoxOpsSummary.Location = new Point(12, 155); textBoxOpsSummary.Size = new Size(1120, 540); textBoxOpsSummary.Multiline = true; textBoxOpsSummary.ReadOnly = true; textBoxOpsSummary.ScrollBars = ScrollBars.Vertical; tabPageCustomers.Controls.Add(textBoxOpsSummary);

        // Reports tab
        tabPageReports.Controls.Add(new Label { Text = "Период с", Location = new Point(12, 16), AutoSize = true });
        dateTimeReportFrom.Location = new Point(12, 36); tabPageReports.Controls.Add(dateTimeReportFrom);
        tabPageReports.Controls.Add(new Label { Text = "по", Location = new Point(230, 16), AutoSize = true });
        dateTimeReportTo.Location = new Point(230, 36); tabPageReports.Controls.Add(dateTimeReportTo);
        buttonRefreshReport.Location = new Point(460, 34); buttonRefreshReport.Size = new Size(150, 28); buttonRefreshReport.Text = "Сформировать отчёт"; buttonRefreshReport.Click += buttonRefreshReport_Click; tabPageReports.Controls.Add(buttonRefreshReport);
        buttonExportReport.Location = new Point(620, 34); buttonExportReport.Size = new Size(150, 28); buttonExportReport.Text = "Экспорт CSV"; buttonExportReport.Click += buttonExportReport_Click; tabPageReports.Controls.Add(buttonExportReport);
        dataGridViewReports.Location = new Point(12, 80); dataGridViewReports.Size = new Size(1120, 560); dataGridViewReports.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; tabPageReports.Controls.Add(dataGridViewReports);
        textBoxReportsStatus.Location = new Point(12, 650); textBoxReportsStatus.Size = new Size(1120, 45); textBoxReportsStatus.Multiline = true; textBoxReportsStatus.ReadOnly = true; tabPageReports.Controls.Add(textBoxReportsStatus);

        // Offers tab
        buttonRefreshOfferCatalog.Location = new Point(12, 16); buttonRefreshOfferCatalog.Size = new Size(150, 28); buttonRefreshOfferCatalog.Text = "Обновить каталог"; buttonRefreshOfferCatalog.Click += buttonRefreshOfferCatalog_Click; tabPageOffers.Controls.Add(buttonRefreshOfferCatalog);
        buttonOpenOfferEditor.Location = new Point(172, 16); buttonOpenOfferEditor.Size = new Size(150, 28); buttonOpenOfferEditor.Text = "Добавить"; buttonOpenOfferEditor.Click += buttonOpenOfferEditor_Click; tabPageOffers.Controls.Add(buttonOpenOfferEditor);
        buttonEditSelectedOffer.Location = new Point(332, 16); buttonEditSelectedOffer.Size = new Size(150, 28); buttonEditSelectedOffer.Text = "Изменить"; buttonEditSelectedOffer.Click += buttonEditSelectedOffer_Click; tabPageOffers.Controls.Add(buttonEditSelectedOffer);
        buttonDeleteSelectedOffer.Location = new Point(492, 16); buttonDeleteSelectedOffer.Size = new Size(170, 28); buttonDeleteSelectedOffer.Text = "Отключить / архивировать"; buttonDeleteSelectedOffer.Click += buttonDeleteSelectedOffer_Click; tabPageOffers.Controls.Add(buttonDeleteSelectedOffer);
        tabPageOffers.Controls.Add(new Label { Text = "Активные акции и купоны", Location = new Point(12, 60), AutoSize = true });
        dataGridViewActiveOffers.Location = new Point(12, 82); dataGridViewActiveOffers.Size = new Size(1120, 265); dataGridViewActiveOffers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; tabPageOffers.Controls.Add(dataGridViewActiveOffers);
        tabPageOffers.Controls.Add(new Label { Text = "Архивные / недействительные", Location = new Point(12, 360), AutoSize = true });
        dataGridViewInactiveOffers.Location = new Point(12, 382); dataGridViewInactiveOffers.Size = new Size(1120, 260); dataGridViewInactiveOffers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; tabPageOffers.Controls.Add(dataGridViewInactiveOffers);
        textBoxOffersStatus.Location = new Point(12, 650); textBoxOffersStatus.Size = new Size(1120, 45); textBoxOffersStatus.Multiline = true; textBoxOffersStatus.ReadOnly = true; tabPageOffers.Controls.Add(textBoxOffersStatus);


        labelCurrentRole.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        buttonSwitchUser.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        tabControlMain.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

        textBoxPurchaseCustomerPhone.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        labelPurchaseCustomerInfo.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        labelWorkstationStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        labelQueueStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        labelIncomingPurchase.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        dataGridViewReceiptItems.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
        textBoxDeviceCode.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        textBoxCouponCode.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        numericRequestedBonuses.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        labelCurrentReceipt.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        textBoxTerminal.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        textBoxOperationResult.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        textBoxWorkstation.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        buttonEnsureWorkstation.Anchor = AnchorStyles.Top | AnchorStyles.Right;

        textBoxOpsCustomerPhone.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        labelOpsCustomerInfo.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        textBoxOpsSummary.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

        dataGridViewReports.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        textBoxReportsStatus.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

        dataGridViewActiveOffers.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        dataGridViewInactiveOffers.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        textBoxOffersStatus.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

        textBoxPurchaseCustomerPhone.MaxLength = 12;
        textBoxOpsCustomerPhone.MaxLength = 12;
        textBoxCouponCode.MaxLength = 40;
        textBoxWorkstation.MaxLength = 40;
        dateTimeReportFrom.Format = DateTimePickerFormat.Short;
        dateTimeReportTo.Format = DateTimePickerFormat.Short;
        numericRequestedBonuses.Minimum = 0;

        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1180, 782);
        MinimumSize = new Size(960, 650);
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Рабочее место программы лояльности";
        ((System.ComponentModel.ISupportInitialize)dataGridViewReceiptItems).EndInit();
        ((System.ComponentModel.ISupportInitialize)numericRequestedBonuses).EndInit();
        ((System.ComponentModel.ISupportInitialize)dataGridViewReports).EndInit();
        ((System.ComponentModel.ISupportInitialize)dataGridViewActiveOffers).EndInit();
        ((System.ComponentModel.ISupportInitialize)dataGridViewInactiveOffers).EndInit();
        ResumeLayout(false);
    }
}
