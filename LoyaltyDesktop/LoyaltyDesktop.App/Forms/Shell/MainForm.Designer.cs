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
        tabControlMain = new TabControl();
        tabPagePurchase = new TabPage();
        textBoxPurchaseCustomerPhone = new TextBox();
        buttonSearchCustomer = new Button();
        textBoxWorkstation = new TextBox();
        buttonEnsureWorkstation = new Button();
        labelPurchaseCustomerInfo = new Label();
        labelWorkstationStatus = new Label();
        labelQueueStatus = new Label();
        labelIncomingPurchase = new Label();
        dataGridViewReceiptItems = new DataGridView();
        textBoxDeviceCode = new TextBox();
        textBoxCouponCode = new TextBox();
        numericRequestedBonuses = new NumericUpDown();
        buttonCalculate = new Button();
        buttonConfirm = new Button();
        buttonRollback = new Button();
        labelCurrentReceipt = new Label();
        textBoxTerminal = new TextBox();
        textBoxOperationResult = new TextBox();
        tabPageCustomers = new TabPage();
        textBoxOpsCustomerPhone = new TextBox();
        buttonOpsSearchCustomer = new Button();
        buttonOpenRegistration = new Button();
        buttonOpenRecovery = new Button();
        buttonOpenManualOperations = new Button();
        buttonOpenHistory = new Button();
        labelOpsCustomerInfo = new Label();
        textBoxOpsSummary = new TextBox();
        tabPageReports = new TabPage();
        dateTimeReportFrom = new DateTimePicker();
        dateTimeReportTo = new DateTimePicker();
        buttonRefreshReport = new Button();
        buttonExportReport = new Button();
        dataGridViewReports = new DataGridView();
        textBoxReportsStatus = new TextBox();
        tabPageOffers = new TabPage();
        buttonRefreshOfferCatalog = new Button();
        buttonOpenOfferEditor = new Button();
        buttonEditSelectedOffer = new Button();
        buttonDeleteSelectedOffer = new Button();
        dataGridViewActiveOffers = new DataGridView();
        dataGridViewInactiveOffers = new DataGridView();
        textBoxOffersStatus = new TextBox();
        labelCurrentRole = new Label();
        buttonSwitchUser = new Button();
        tabControlMain.SuspendLayout();
        tabPagePurchase.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)dataGridViewReceiptItems).BeginInit();
        ((System.ComponentModel.ISupportInitialize)numericRequestedBonuses).BeginInit();
        tabPageCustomers.SuspendLayout();
        tabPageReports.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)dataGridViewReports).BeginInit();
        tabPageOffers.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)dataGridViewActiveOffers).BeginInit();
        ((System.ComponentModel.ISupportInitialize)dataGridViewInactiveOffers).BeginInit();
        SuspendLayout();
        // 
        // tabControlMain
        // 
        tabControlMain.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        tabControlMain.Controls.Add(tabPagePurchase);
        tabControlMain.Controls.Add(tabPageCustomers);
        tabControlMain.Controls.Add(tabPageReports);
        tabControlMain.Controls.Add(tabPageOffers);
        tabControlMain.Location = new Point(17, 67);
        tabControlMain.Margin = new Padding(4, 5, 4, 5);
        tabControlMain.Name = "tabControlMain";
        tabControlMain.SelectedIndex = 0;
        tabControlMain.Size = new Size(1650, 1217);
        tabControlMain.TabIndex = 2;
        // 
        // tabPagePurchase
        // 
        tabPagePurchase.Controls.Add(textBoxPurchaseCustomerPhone);
        tabPagePurchase.Controls.Add(buttonSearchCustomer);
        tabPagePurchase.Controls.Add(textBoxWorkstation);
        tabPagePurchase.Controls.Add(buttonEnsureWorkstation);
        tabPagePurchase.Controls.Add(labelPurchaseCustomerInfo);
        tabPagePurchase.Controls.Add(labelWorkstationStatus);
        tabPagePurchase.Controls.Add(labelQueueStatus);
        tabPagePurchase.Controls.Add(labelIncomingPurchase);
        tabPagePurchase.Controls.Add(dataGridViewReceiptItems);
        tabPagePurchase.Controls.Add(textBoxDeviceCode);
        tabPagePurchase.Controls.Add(textBoxCouponCode);
        tabPagePurchase.Controls.Add(numericRequestedBonuses);
        tabPagePurchase.Controls.Add(buttonCalculate);
        tabPagePurchase.Controls.Add(buttonConfirm);
        tabPagePurchase.Controls.Add(buttonRollback);
        tabPagePurchase.Controls.Add(labelCurrentReceipt);
        tabPagePurchase.Controls.Add(textBoxTerminal);
        tabPagePurchase.Controls.Add(textBoxOperationResult);
        tabPagePurchase.Location = new Point(4, 34);
        tabPagePurchase.Margin = new Padding(4, 5, 4, 5);
        tabPagePurchase.Name = "tabPagePurchase";
        tabPagePurchase.Padding = new Padding(9, 10, 9, 10);
        tabPagePurchase.Size = new Size(1642, 1179);
        tabPagePurchase.TabIndex = 0;
        tabPagePurchase.Text = "Проведение покупок";
        // 
        // textBoxPurchaseCustomerPhone
        // 
        textBoxPurchaseCustomerPhone.Location = new Point(17, 60);
        textBoxPurchaseCustomerPhone.Margin = new Padding(4, 5, 4, 5);
        textBoxPurchaseCustomerPhone.MaxLength = 12;
        textBoxPurchaseCustomerPhone.Name = "textBoxPurchaseCustomerPhone";
        textBoxPurchaseCustomerPhone.Size = new Size(255, 31);
        textBoxPurchaseCustomerPhone.TabIndex = 1;
        // 
        // buttonSearchCustomer
        // 
        buttonSearchCustomer.Location = new Point(286, 58);
        buttonSearchCustomer.Margin = new Padding(4, 5, 4, 5);
        buttonSearchCustomer.Name = "buttonSearchCustomer";
        buttonSearchCustomer.Size = new Size(186, 42);
        buttonSearchCustomer.TabIndex = 2;
        buttonSearchCustomer.Text = "Выбрать клиента";
        buttonSearchCustomer.Click += buttonSearchCustomer_Click;
        // 
        // textBoxWorkstation
        // 
        textBoxWorkstation.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        textBoxWorkstation.Location = new Point(1264, 60);
        textBoxWorkstation.Margin = new Padding(4, 5, 4, 5);
        textBoxWorkstation.MaxLength = 40;
        textBoxWorkstation.Name = "textBoxWorkstation";
        textBoxWorkstation.Size = new Size(155, 31);
        textBoxWorkstation.TabIndex = 4;
        // 
        // buttonEnsureWorkstation
        // 
        buttonEnsureWorkstation.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        buttonEnsureWorkstation.Location = new Point(1436, 58);
        buttonEnsureWorkstation.Margin = new Padding(4, 5, 4, 5);
        buttonEnsureWorkstation.Name = "buttonEnsureWorkstation";
        buttonEnsureWorkstation.Size = new Size(186, 42);
        buttonEnsureWorkstation.TabIndex = 5;
        buttonEnsureWorkstation.Text = "Переподключить";
        buttonEnsureWorkstation.Click += buttonEnsureWorkstation_Click;
        // 
        // labelPurchaseCustomerInfo
        // 
        labelPurchaseCustomerInfo.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        labelPurchaseCustomerInfo.Location = new Point(17, 125);
        labelPurchaseCustomerInfo.Margin = new Padding(4, 0, 4, 0);
        labelPurchaseCustomerInfo.Name = "labelPurchaseCustomerInfo";
        labelPurchaseCustomerInfo.Size = new Size(829, 33);
        labelPurchaseCustomerInfo.TabIndex = 6;
        // 
        // labelWorkstationStatus
        // 
        labelWorkstationStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        labelWorkstationStatus.Location = new Point(857, 125);
        labelWorkstationStatus.Margin = new Padding(4, 0, 4, 0);
        labelWorkstationStatus.Name = "labelWorkstationStatus";
        labelWorkstationStatus.Size = new Size(764, 33);
        labelWorkstationStatus.TabIndex = 7;
        // 
        // labelQueueStatus
        // 
        labelQueueStatus.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        labelQueueStatus.Location = new Point(17, 167);
        labelQueueStatus.Margin = new Padding(4, 0, 4, 0);
        labelQueueStatus.Name = "labelQueueStatus";
        labelQueueStatus.Size = new Size(1604, 33);
        labelQueueStatus.TabIndex = 8;
        // 
        // labelIncomingPurchase
        // 
        labelIncomingPurchase.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        labelIncomingPurchase.Location = new Point(17, 208);
        labelIncomingPurchase.Margin = new Padding(4, 0, 4, 0);
        labelIncomingPurchase.Name = "labelIncomingPurchase";
        labelIncomingPurchase.Size = new Size(1604, 37);
        labelIncomingPurchase.TabIndex = 9;
        // 
        // dataGridViewReceiptItems
        // 
        dataGridViewReceiptItems.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        dataGridViewReceiptItems.ColumnHeadersHeight = 34;
        dataGridViewReceiptItems.Location = new Point(17, 258);
        dataGridViewReceiptItems.Margin = new Padding(4, 5, 4, 5);
        dataGridViewReceiptItems.Name = "dataGridViewReceiptItems";
        dataGridViewReceiptItems.ReadOnly = true;
        dataGridViewReceiptItems.RowHeadersWidth = 62;
        dataGridViewReceiptItems.Size = new Size(800, 367);
        dataGridViewReceiptItems.TabIndex = 10;
        // 
        // textBoxDeviceCode
        // 
        textBoxDeviceCode.Location = new Point(843, 292);
        textBoxDeviceCode.Margin = new Padding(4, 5, 4, 5);
        textBoxDeviceCode.Name = "textBoxDeviceCode";
        textBoxDeviceCode.ReadOnly = true;
        textBoxDeviceCode.Size = new Size(255, 31);
        textBoxDeviceCode.TabIndex = 12;
        // 
        // textBoxCouponCode
        // 
        textBoxCouponCode.Location = new Point(843, 383);
        textBoxCouponCode.Margin = new Padding(4, 5, 4, 5);
        textBoxCouponCode.MaxLength = 40;
        textBoxCouponCode.Name = "textBoxCouponCode";
        textBoxCouponCode.Size = new Size(255, 31);
        textBoxCouponCode.TabIndex = 14;
        // 
        // numericRequestedBonuses
        // 
        numericRequestedBonuses.DecimalPlaces = 2;
        numericRequestedBonuses.Location = new Point(843, 475);
        numericRequestedBonuses.Margin = new Padding(4, 5, 4, 5);
        numericRequestedBonuses.Maximum = new decimal(new int[] { 100000, 0, 0, 0 });
        numericRequestedBonuses.Name = "numericRequestedBonuses";
        numericRequestedBonuses.Size = new Size(171, 31);
        numericRequestedBonuses.TabIndex = 16;
        // 
        // buttonCalculate
        // 
        buttonCalculate.Location = new Point(843, 542);
        buttonCalculate.Margin = new Padding(4, 5, 4, 5);
        buttonCalculate.Name = "buttonCalculate";
        buttonCalculate.Size = new Size(371, 50);
        buttonCalculate.TabIndex = 17;
        buttonCalculate.Text = "Рассчитать и отправить на кассу";
        buttonCalculate.Click += buttonCalculate_Click;
        // 
        // buttonConfirm
        // 
        buttonConfirm.Location = new Point(1229, 542);
        buttonConfirm.Margin = new Padding(4, 5, 4, 5);
        buttonConfirm.Name = "buttonConfirm";
        buttonConfirm.Size = new Size(186, 50);
        buttonConfirm.TabIndex = 18;
        buttonConfirm.Text = "Скрыто";
        buttonConfirm.Visible = false;
        buttonConfirm.Click += buttonConfirm_Click;
        // 
        // buttonRollback
        // 
        buttonRollback.Location = new Point(1429, 542);
        buttonRollback.Margin = new Padding(4, 5, 4, 5);
        buttonRollback.Name = "buttonRollback";
        buttonRollback.Size = new Size(186, 50);
        buttonRollback.TabIndex = 19;
        buttonRollback.Text = "Скрыто";
        buttonRollback.Visible = false;
        buttonRollback.Click += buttonRollback_Click;
        // 
        // labelCurrentReceipt
        // 
        labelCurrentReceipt.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        labelCurrentReceipt.Location = new Point(843, 608);
        labelCurrentReceipt.Margin = new Padding(4, 0, 4, 0);
        labelCurrentReceipt.Name = "labelCurrentReceipt";
        labelCurrentReceipt.Size = new Size(779, 33);
        labelCurrentReceipt.TabIndex = 20;
        // 
        // textBoxTerminal
        // 
        textBoxTerminal.Location = new Point(17, 683);
        textBoxTerminal.Margin = new Padding(4, 5, 4, 5);
        textBoxTerminal.Multiline = true;
        textBoxTerminal.Name = "textBoxTerminal";
        textBoxTerminal.ReadOnly = true;
        textBoxTerminal.ScrollBars = ScrollBars.Vertical;
        textBoxTerminal.Size = new Size(798, 472);
        textBoxTerminal.TabIndex = 22;
        // 
        // textBoxOperationResult
        // 
        textBoxOperationResult.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        textBoxOperationResult.Location = new Point(843, 683);
        textBoxOperationResult.Margin = new Padding(4, 5, 4, 5);
        textBoxOperationResult.Multiline = true;
        textBoxOperationResult.Name = "textBoxOperationResult";
        textBoxOperationResult.ReadOnly = true;
        textBoxOperationResult.ScrollBars = ScrollBars.Vertical;
        textBoxOperationResult.Size = new Size(777, 472);
        textBoxOperationResult.TabIndex = 24;
        // 
        // tabPageCustomers
        // 
        tabPageCustomers.Controls.Add(textBoxOpsCustomerPhone);
        tabPageCustomers.Controls.Add(buttonOpsSearchCustomer);
        tabPageCustomers.Controls.Add(buttonOpenRegistration);
        tabPageCustomers.Controls.Add(buttonOpenRecovery);
        tabPageCustomers.Controls.Add(buttonOpenManualOperations);
        tabPageCustomers.Controls.Add(buttonOpenHistory);
        tabPageCustomers.Controls.Add(labelOpsCustomerInfo);
        tabPageCustomers.Controls.Add(textBoxOpsSummary);
        tabPageCustomers.Location = new Point(4, 34);
        tabPageCustomers.Margin = new Padding(4, 5, 4, 5);
        tabPageCustomers.Name = "tabPageCustomers";
        tabPageCustomers.Padding = new Padding(9, 10, 9, 10);
        tabPageCustomers.Size = new Size(1642, 1179);
        tabPageCustomers.TabIndex = 1;
        tabPageCustomers.Text = "Клиенты и операции";
        // 
        // textBoxOpsCustomerPhone
        // 
        textBoxOpsCustomerPhone.Location = new Point(17, 60);
        textBoxOpsCustomerPhone.Margin = new Padding(4, 5, 4, 5);
        textBoxOpsCustomerPhone.MaxLength = 12;
        textBoxOpsCustomerPhone.Name = "textBoxOpsCustomerPhone";
        textBoxOpsCustomerPhone.Size = new Size(255, 31);
        textBoxOpsCustomerPhone.TabIndex = 1;
        // 
        // buttonOpsSearchCustomer
        // 
        buttonOpsSearchCustomer.Location = new Point(286, 58);
        buttonOpsSearchCustomer.Margin = new Padding(4, 5, 4, 5);
        buttonOpsSearchCustomer.Name = "buttonOpsSearchCustomer";
        buttonOpsSearchCustomer.Size = new Size(200, 42);
        buttonOpsSearchCustomer.TabIndex = 2;
        buttonOpsSearchCustomer.Text = "Найти клиента";
        buttonOpsSearchCustomer.Click += buttonOpsSearchCustomer_Click;
        // 
        // buttonOpenRegistration
        // 
        buttonOpenRegistration.Location = new Point(17, 133);
        buttonOpenRegistration.Margin = new Padding(4, 5, 4, 5);
        buttonOpenRegistration.Name = "buttonOpenRegistration";
        buttonOpenRegistration.Size = new Size(243, 50);
        buttonOpenRegistration.TabIndex = 3;
        buttonOpenRegistration.Text = "Регистрация клиента";
        buttonOpenRegistration.Click += buttonOpenRegistration_Click;
        // 
        // buttonOpenRecovery
        // 
        buttonOpenRecovery.Location = new Point(274, 133);
        buttonOpenRecovery.Margin = new Padding(4, 5, 4, 5);
        buttonOpenRecovery.Name = "buttonOpenRecovery";
        buttonOpenRecovery.Size = new Size(243, 50);
        buttonOpenRecovery.TabIndex = 4;
        buttonOpenRecovery.Text = "Смена номера / карта";
        buttonOpenRecovery.Click += buttonOpenRecovery_Click;
        // 
        // buttonOpenManualOperations
        // 
        buttonOpenManualOperations.Location = new Point(531, 133);
        buttonOpenManualOperations.Margin = new Padding(4, 5, 4, 5);
        buttonOpenManualOperations.Name = "buttonOpenManualOperations";
        buttonOpenManualOperations.Size = new Size(271, 50);
        buttonOpenManualOperations.TabIndex = 5;
        buttonOpenManualOperations.Text = "Ручная корректировка";
        buttonOpenManualOperations.Click += buttonOpenManualOperations_Click;
        // 
        // buttonOpenHistory
        // 
        buttonOpenHistory.Location = new Point(817, 133);
        buttonOpenHistory.Margin = new Padding(4, 5, 4, 5);
        buttonOpenHistory.Name = "buttonOpenHistory";
        buttonOpenHistory.Size = new Size(243, 50);
        buttonOpenHistory.TabIndex = 6;
        buttonOpenHistory.Text = "История начислений";
        buttonOpenHistory.Click += buttonOpenHistory_Click;
        // 
        // labelOpsCustomerInfo
        // 
        labelOpsCustomerInfo.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        labelOpsCustomerInfo.Location = new Point(17, 208);
        labelOpsCustomerInfo.Margin = new Padding(4, 0, 4, 0);
        labelOpsCustomerInfo.Name = "labelOpsCustomerInfo";
        labelOpsCustomerInfo.Size = new Size(1600, 37);
        labelOpsCustomerInfo.TabIndex = 7;
        // 
        // textBoxOpsSummary
        // 
        textBoxOpsSummary.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        textBoxOpsSummary.Location = new Point(17, 258);
        textBoxOpsSummary.Margin = new Padding(4, 5, 4, 5);
        textBoxOpsSummary.Multiline = true;
        textBoxOpsSummary.Name = "textBoxOpsSummary";
        textBoxOpsSummary.ReadOnly = true;
        textBoxOpsSummary.ScrollBars = ScrollBars.Vertical;
        textBoxOpsSummary.Size = new Size(1598, 897);
        textBoxOpsSummary.TabIndex = 8;
        // 
        // tabPageReports
        // 
        tabPageReports.Controls.Add(dateTimeReportFrom);
        tabPageReports.Controls.Add(dateTimeReportTo);
        tabPageReports.Controls.Add(buttonRefreshReport);
        tabPageReports.Controls.Add(buttonExportReport);
        tabPageReports.Controls.Add(dataGridViewReports);
        tabPageReports.Controls.Add(textBoxReportsStatus);
        tabPageReports.Location = new Point(4, 34);
        tabPageReports.Margin = new Padding(4, 5, 4, 5);
        tabPageReports.Name = "tabPageReports";
        tabPageReports.Padding = new Padding(9, 10, 9, 10);
        tabPageReports.Size = new Size(1642, 1179);
        tabPageReports.TabIndex = 2;
        tabPageReports.Text = "Отчёты";
        // 
        // dateTimeReportFrom
        // 
        dateTimeReportFrom.Format = DateTimePickerFormat.Short;
        dateTimeReportFrom.Location = new Point(17, 60);
        dateTimeReportFrom.Margin = new Padding(4, 5, 4, 5);
        dateTimeReportFrom.Name = "dateTimeReportFrom";
        dateTimeReportFrom.Size = new Size(284, 31);
        dateTimeReportFrom.TabIndex = 1;
        // 
        // dateTimeReportTo
        // 
        dateTimeReportTo.Format = DateTimePickerFormat.Short;
        dateTimeReportTo.Location = new Point(329, 60);
        dateTimeReportTo.Margin = new Padding(4, 5, 4, 5);
        dateTimeReportTo.Name = "dateTimeReportTo";
        dateTimeReportTo.Size = new Size(284, 31);
        dateTimeReportTo.TabIndex = 3;
        // 
        // buttonRefreshReport
        // 
        buttonRefreshReport.Location = new Point(657, 57);
        buttonRefreshReport.Margin = new Padding(4, 5, 4, 5);
        buttonRefreshReport.Name = "buttonRefreshReport";
        buttonRefreshReport.Size = new Size(214, 47);
        buttonRefreshReport.TabIndex = 4;
        buttonRefreshReport.Text = "Сформировать отчёт";
        buttonRefreshReport.Click += buttonRefreshReport_Click;
        // 
        // buttonExportReport
        // 
        buttonExportReport.Location = new Point(886, 57);
        buttonExportReport.Margin = new Padding(4, 5, 4, 5);
        buttonExportReport.Name = "buttonExportReport";
        buttonExportReport.Size = new Size(214, 47);
        buttonExportReport.TabIndex = 5;
        buttonExportReport.Text = "Экспорт CSV";
        buttonExportReport.Click += buttonExportReport_Click;
        // 
        // dataGridViewReports
        // 
        dataGridViewReports.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        dataGridViewReports.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        dataGridViewReports.ColumnHeadersHeight = 34;
        dataGridViewReports.Location = new Point(17, 133);
        dataGridViewReports.Margin = new Padding(4, 5, 4, 5);
        dataGridViewReports.Name = "dataGridViewReports";
        dataGridViewReports.RowHeadersWidth = 62;
        dataGridViewReports.Size = new Size(1600, 933);
        dataGridViewReports.TabIndex = 6;
        // 
        // textBoxReportsStatus
        // 
        textBoxReportsStatus.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        textBoxReportsStatus.Location = new Point(17, 1083);
        textBoxReportsStatus.Margin = new Padding(4, 5, 4, 5);
        textBoxReportsStatus.Multiline = true;
        textBoxReportsStatus.Name = "textBoxReportsStatus";
        textBoxReportsStatus.ReadOnly = true;
        textBoxReportsStatus.Size = new Size(1598, 72);
        textBoxReportsStatus.TabIndex = 7;
        // 
        // tabPageOffers
        // 
        tabPageOffers.Controls.Add(buttonRefreshOfferCatalog);
        tabPageOffers.Controls.Add(buttonOpenOfferEditor);
        tabPageOffers.Controls.Add(buttonEditSelectedOffer);
        tabPageOffers.Controls.Add(buttonDeleteSelectedOffer);
        tabPageOffers.Controls.Add(dataGridViewActiveOffers);
        tabPageOffers.Controls.Add(dataGridViewInactiveOffers);
        tabPageOffers.Controls.Add(textBoxOffersStatus);
        tabPageOffers.Location = new Point(4, 34);
        tabPageOffers.Margin = new Padding(4, 5, 4, 5);
        tabPageOffers.Name = "tabPageOffers";
        tabPageOffers.Padding = new Padding(9, 10, 9, 10);
        tabPageOffers.Size = new Size(1642, 1179);
        tabPageOffers.TabIndex = 3;
        tabPageOffers.Text = "Акции и купоны";
        // 
        // buttonRefreshOfferCatalog
        // 
        buttonRefreshOfferCatalog.Location = new Point(17, 27);
        buttonRefreshOfferCatalog.Margin = new Padding(4, 5, 4, 5);
        buttonRefreshOfferCatalog.Name = "buttonRefreshOfferCatalog";
        buttonRefreshOfferCatalog.Size = new Size(214, 47);
        buttonRefreshOfferCatalog.TabIndex = 0;
        buttonRefreshOfferCatalog.Text = "Обновить каталог";
        buttonRefreshOfferCatalog.Click += buttonRefreshOfferCatalog_Click;
        // 
        // buttonOpenOfferEditor
        // 
        buttonOpenOfferEditor.Location = new Point(246, 27);
        buttonOpenOfferEditor.Margin = new Padding(4, 5, 4, 5);
        buttonOpenOfferEditor.Name = "buttonOpenOfferEditor";
        buttonOpenOfferEditor.Size = new Size(214, 47);
        buttonOpenOfferEditor.TabIndex = 1;
        buttonOpenOfferEditor.Text = "Добавить";
        buttonOpenOfferEditor.Click += buttonOpenOfferEditor_Click;
        // 
        // buttonEditSelectedOffer
        // 
        buttonEditSelectedOffer.Location = new Point(474, 27);
        buttonEditSelectedOffer.Margin = new Padding(4, 5, 4, 5);
        buttonEditSelectedOffer.Name = "buttonEditSelectedOffer";
        buttonEditSelectedOffer.Size = new Size(214, 47);
        buttonEditSelectedOffer.TabIndex = 2;
        buttonEditSelectedOffer.Text = "Изменить";
        buttonEditSelectedOffer.Click += buttonEditSelectedOffer_Click;
        // 
        // buttonDeleteSelectedOffer
        // 
        buttonDeleteSelectedOffer.Location = new Point(703, 27);
        buttonDeleteSelectedOffer.Margin = new Padding(4, 5, 4, 5);
        buttonDeleteSelectedOffer.Name = "buttonDeleteSelectedOffer";
        buttonDeleteSelectedOffer.Size = new Size(243, 47);
        buttonDeleteSelectedOffer.TabIndex = 3;
        buttonDeleteSelectedOffer.Text = "Отключить / архивировать";
        buttonDeleteSelectedOffer.Click += buttonDeleteSelectedOffer_Click;
        // 
        // dataGridViewActiveOffers
        // 
        dataGridViewActiveOffers.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        dataGridViewActiveOffers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        dataGridViewActiveOffers.ColumnHeadersHeight = 34;
        dataGridViewActiveOffers.Location = new Point(17, 137);
        dataGridViewActiveOffers.Margin = new Padding(4, 5, 4, 5);
        dataGridViewActiveOffers.Name = "dataGridViewActiveOffers";
        dataGridViewActiveOffers.RowHeadersWidth = 62;
        dataGridViewActiveOffers.Size = new Size(1600, 442);
        dataGridViewActiveOffers.TabIndex = 5;
        // 
        // dataGridViewInactiveOffers
        // 
        dataGridViewInactiveOffers.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        dataGridViewInactiveOffers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        dataGridViewInactiveOffers.ColumnHeadersHeight = 34;
        dataGridViewInactiveOffers.Location = new Point(17, 637);
        dataGridViewInactiveOffers.Margin = new Padding(4, 5, 4, 5);
        dataGridViewInactiveOffers.Name = "dataGridViewInactiveOffers";
        dataGridViewInactiveOffers.RowHeadersWidth = 62;
        dataGridViewInactiveOffers.Size = new Size(1600, 433);
        dataGridViewInactiveOffers.TabIndex = 7;
        // 
        // textBoxOffersStatus
        // 
        textBoxOffersStatus.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        textBoxOffersStatus.Location = new Point(17, 1083);
        textBoxOffersStatus.Margin = new Padding(4, 5, 4, 5);
        textBoxOffersStatus.Multiline = true;
        textBoxOffersStatus.Name = "textBoxOffersStatus";
        textBoxOffersStatus.ReadOnly = true;
        textBoxOffersStatus.Size = new Size(1598, 72);
        textBoxOffersStatus.TabIndex = 8;
        // 
        // labelCurrentRole
        // 
        labelCurrentRole.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        labelCurrentRole.Location = new Point(17, 17);
        labelCurrentRole.Margin = new Padding(4, 0, 4, 0);
        labelCurrentRole.Name = "labelCurrentRole";
        labelCurrentRole.Size = new Size(1357, 33);
        labelCurrentRole.TabIndex = 0;
        // 
        // buttonSwitchUser
        // 
        buttonSwitchUser.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        buttonSwitchUser.Location = new Point(1486, 10);
        buttonSwitchUser.Margin = new Padding(4, 5, 4, 5);
        buttonSwitchUser.Name = "buttonSwitchUser";
        buttonSwitchUser.Size = new Size(179, 47);
        buttonSwitchUser.TabIndex = 1;
        buttonSwitchUser.Text = "Сменить пользователя";
        buttonSwitchUser.Click += buttonSwitchUser_Click;
        // 
        // MainForm
        // 
        AutoScaleDimensions = new SizeF(10F, 25F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1686, 1303);
        Controls.Add(labelCurrentRole);
        Controls.Add(buttonSwitchUser);
        Controls.Add(tabControlMain);
        Margin = new Padding(4, 5, 4, 5);
        MinimumSize = new Size(1362, 1046);
        Name = "MainForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Рабочее место программы лояльности";
        tabControlMain.ResumeLayout(false);
        tabPagePurchase.ResumeLayout(false);
        tabPagePurchase.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)dataGridViewReceiptItems).EndInit();
        ((System.ComponentModel.ISupportInitialize)numericRequestedBonuses).EndInit();
        tabPageCustomers.ResumeLayout(false);
        tabPageCustomers.PerformLayout();
        tabPageReports.ResumeLayout(false);
        tabPageReports.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)dataGridViewReports).EndInit();
        tabPageOffers.ResumeLayout(false);
        tabPageOffers.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)dataGridViewActiveOffers).EndInit();
        ((System.ComponentModel.ISupportInitialize)dataGridViewInactiveOffers).EndInit();
        ResumeLayout(false);
    }
}
