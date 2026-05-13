namespace LoyaltyDesktop.App.Forms.Purchases;

partial class PurchaseInitiationForm
{
    private System.ComponentModel.IContainer? components = null;
    private TextBox textBoxHost = null!;
    private TextBox textBoxUser = null!;
    private TextBox textBoxPassword = null!;
    private TextBox textBoxExchange = null!;
    private TextBox textBoxRoutingKey = null!;
    private TextBox textBoxErpOnlyExchange = null!;
    private TextBox textBoxErpOnlyRoutingKey = null!;
    private TextBox textBoxWorkstation = null!;
    private TextBox textBoxDeviceCode = null!;
    private NumericUpDown numericReceiptId = null!;
    private NumericUpDown numericInitialAmount = null!;
    private CheckBox checkBoxManualAmount = null!;
    private CheckBox checkBoxSendToLoyalty = null!;
    private Button buttonFillDemo = null!;
    private Button buttonAddRow = null!;
    private Button buttonClearRows = null!;
    private Button buttonRecalculate = null!;
    private Button buttonPublish = null!;
    private DataGridView dataGridViewItems = null!;
    private TextBox textBoxLog = null!;
    private Label labelCalculatedAmount = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components is not null) components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        textBoxHost = new TextBox();
        textBoxUser = new TextBox();
        textBoxPassword = new TextBox();
        textBoxExchange = new TextBox();
        textBoxRoutingKey = new TextBox();
        textBoxErpOnlyExchange = new TextBox();
        textBoxErpOnlyRoutingKey = new TextBox();
        textBoxWorkstation = new TextBox();
        textBoxDeviceCode = new TextBox();
        numericReceiptId = new NumericUpDown();
        numericInitialAmount = new NumericUpDown();
        checkBoxManualAmount = new CheckBox();
        checkBoxSendToLoyalty = new CheckBox();
        buttonFillDemo = new Button();
        buttonAddRow = new Button();
        buttonClearRows = new Button();
        buttonRecalculate = new Button();
        buttonPublish = new Button();
        dataGridViewItems = new DataGridView();
        textBoxLog = new TextBox();
        labelCalculatedAmount = new Label();
        ((System.ComponentModel.ISupportInitialize)numericReceiptId).BeginInit();
        ((System.ComponentModel.ISupportInitialize)numericInitialAmount).BeginInit();
        ((System.ComponentModel.ISupportInitialize)dataGridViewItems).BeginInit();
        SuspendLayout();

        Controls.Add(new GroupBox { Text = "RabbitMQ и маршрутизация", Location = new Point(12, 12), Size = new Size(1040, 92) });
        var gb = (GroupBox)Controls[0];
        gb.Controls.Add(new Label { Text = "Сервер", Location = new Point(12, 24), AutoSize = true });
        textBoxHost.Location = new Point(55, 21); textBoxHost.Size = new Size(110, 23); gb.Controls.Add(textBoxHost);
        gb.Controls.Add(new Label { Text = "Логин", Location = new Point(180, 24), AutoSize = true });
        textBoxUser.Location = new Point(220, 21); textBoxUser.Size = new Size(90, 23); gb.Controls.Add(textBoxUser);
        gb.Controls.Add(new Label { Text = "Пароль", Location = new Point(325, 24), AutoSize = true });
        textBoxPassword.Location = new Point(390, 21); textBoxPassword.Size = new Size(90, 23); textBoxPassword.UseSystemPasswordChar = true; gb.Controls.Add(textBoxPassword);
        gb.Controls.Add(new Label { Text = "Обменник", Location = new Point(495, 24), AutoSize = true });
        textBoxExchange.Location = new Point(560, 21); textBoxExchange.Size = new Size(170, 23); gb.Controls.Add(textBoxExchange);
        gb.Controls.Add(new Label { Text = "Ключ маршрута", Location = new Point(12, 55), AutoSize = true });
        textBoxRoutingKey.Location = new Point(90, 52); textBoxRoutingKey.Size = new Size(190, 23); gb.Controls.Add(textBoxRoutingKey);
        gb.Controls.Add(new Label { Text = "Только ERP: обменник", Location = new Point(296, 55), AutoSize = true });
        textBoxErpOnlyExchange.Location = new Point(385, 52); textBoxErpOnlyExchange.Size = new Size(150, 23); gb.Controls.Add(textBoxErpOnlyExchange);
        gb.Controls.Add(new Label { Text = "Только ERP: ключ", Location = new Point(545, 55), AutoSize = true });
        textBoxErpOnlyRoutingKey.Location = new Point(618, 52); textBoxErpOnlyRoutingKey.Size = new Size(150, 23); gb.Controls.Add(textBoxErpOnlyRoutingKey);
        gb.Controls.Add(new Label { Text = "Рабочее место", Location = new Point(782, 24), AutoSize = true });
        textBoxWorkstation.Location = new Point(860, 21); textBoxWorkstation.Size = new Size(90, 23); gb.Controls.Add(textBoxWorkstation);
        gb.Controls.Add(new Label { Text = "Устройство", Location = new Point(782, 55), AutoSize = true });
        textBoxDeviceCode.Location = new Point(860, 52); textBoxDeviceCode.Size = new Size(150, 23); gb.Controls.Add(textBoxDeviceCode);

        Controls.Add(new GroupBox { Text = "Тестовая покупка", Location = new Point(12, 112), Size = new Size(1040, 500) });
        var gb2 = (GroupBox)Controls[1];
        gb2.Controls.Add(new Label { Text = "№ чека", Location = new Point(15, 30), AutoSize = true });
        numericReceiptId.Location = new Point(75, 27); numericReceiptId.Maximum = 1000000; gb2.Controls.Add(numericReceiptId);
        checkBoxManualAmount.Location = new Point(180, 28); checkBoxManualAmount.Text = "Ввести сумму вручную"; checkBoxManualAmount.AutoSize = true; checkBoxManualAmount.CheckedChanged += checkBoxManualAmount_CheckedChanged; gb2.Controls.Add(checkBoxManualAmount);
        gb2.Controls.Add(new Label { Text = "Сумма", Location = new Point(360, 30), AutoSize = true });
        numericInitialAmount.Location = new Point(430, 27); numericInitialAmount.DecimalPlaces = 2; numericInitialAmount.Maximum = 1000000; numericInitialAmount.Enabled = false; gb2.Controls.Add(numericInitialAmount);
        labelCalculatedAmount.Location = new Point(585, 30); labelCalculatedAmount.Size = new Size(220, 23); gb2.Controls.Add(labelCalculatedAmount);
        checkBoxSendToLoyalty.Location = new Point(810, 28); checkBoxSendToLoyalty.Text = "Через модуль лояльности"; checkBoxSendToLoyalty.Checked = true; checkBoxSendToLoyalty.AutoSize = true; gb2.Controls.Add(checkBoxSendToLoyalty);

        buttonFillDemo.Location = new Point(15, 62); buttonFillDemo.Size = new Size(145, 28); buttonFillDemo.Text = "Заполнить демо-чек"; buttonFillDemo.Click += buttonFillDemo_Click; gb2.Controls.Add(buttonFillDemo);
        buttonAddRow.Location = new Point(170, 62); buttonAddRow.Size = new Size(120, 28); buttonAddRow.Text = "Добавить строку"; buttonAddRow.Click += buttonAddRow_Click; gb2.Controls.Add(buttonAddRow);
        buttonClearRows.Location = new Point(300, 62); buttonClearRows.Size = new Size(120, 28); buttonClearRows.Text = "Очистить строки"; buttonClearRows.Click += buttonClearRows_Click; gb2.Controls.Add(buttonClearRows);
        buttonRecalculate.Location = new Point(430, 62); buttonRecalculate.Size = new Size(140, 28); buttonRecalculate.Text = "Пересчитать сумму"; buttonRecalculate.Click += buttonRecalculate_Click; gb2.Controls.Add(buttonRecalculate);
        buttonPublish.Location = new Point(810, 55); buttonPublish.Size = new Size(200, 42); buttonPublish.Text = "Создать / отправить покупку"; buttonPublish.Click += buttonPublish_Click; gb2.Controls.Add(buttonPublish);

        dataGridViewItems.Location = new Point(15, 105); dataGridViewItems.Size = new Size(995, 240); dataGridViewItems.AllowUserToAddRows = true; dataGridViewItems.AllowUserToDeleteRows = true; dataGridViewItems.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; dataGridViewItems.CellValueChanged += dataGridViewItems_CellValueChanged; dataGridViewItems.RowsRemoved += dataGridViewItems_RowsRemoved; gb2.Controls.Add(dataGridViewItems);
        dataGridViewItems.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "ProductId", HeaderText = "Товар" });
        dataGridViewItems.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Quantity", HeaderText = "Количество" });
        dataGridViewItems.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Price", HeaderText = "Цена" });
        dataGridViewItems.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CategoryId", HeaderText = "Категория" });

        gb2.Controls.Add(new Label { Text = "Журнал публикации", Location = new Point(15, 362), AutoSize = true });
        textBoxLog.Location = new Point(15, 382); textBoxLog.Size = new Size(995, 100); textBoxLog.Multiline = true; textBoxLog.ReadOnly = true; textBoxLog.ScrollBars = ScrollBars.Vertical; gb2.Controls.Add(textBoxLog);

        ClientSize = new Size(1064, 624);
        StartPosition = FormStartPosition.CenterParent;
        Text = "Создание тестовой покупки";
        ((System.ComponentModel.ISupportInitialize)numericReceiptId).EndInit();
        ((System.ComponentModel.ISupportInitialize)numericInitialAmount).EndInit();
        ((System.ComponentModel.ISupportInitialize)dataGridViewItems).EndInit();
        ResumeLayout(false);
    }
}
