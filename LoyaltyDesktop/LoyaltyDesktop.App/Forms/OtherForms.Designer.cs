namespace LoyaltyDesktop.App.Forms;

partial class CustomerHistoryForm
{
    private System.ComponentModel.IContainer components = null; private Label labelCustomer; private DataGridView dataGridViewHistory; private DataGridView dataGridViewOffers;
    protected override void Dispose(bool disposing) { if (disposing && (components != null)) components.Dispose(); base.Dispose(disposing); }
    private void InitializeComponent() { labelCustomer = new Label(); dataGridViewHistory = new DataGridView(); dataGridViewOffers = new DataGridView(); ((System.ComponentModel.ISupportInitialize)dataGridViewHistory).BeginInit(); ((System.ComponentModel.ISupportInitialize)dataGridViewOffers).BeginInit(); SuspendLayout(); labelCustomer.Location = new Point(12, 10); labelCustomer.Size = new Size(730, 20); Controls.Add(labelCustomer); dataGridViewHistory.Location = new Point(12, 40); dataGridViewHistory.Size = new Size(760, 180); dataGridViewHistory.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; Controls.Add(dataGridViewHistory); dataGridViewOffers.Location = new Point(12, 236); dataGridViewOffers.Size = new Size(760, 200); dataGridViewOffers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; Controls.Add(dataGridViewOffers); ClientSize = new Size(784, 450); StartPosition = FormStartPosition.CenterParent; Text = "История клиента"; ((System.ComponentModel.ISupportInitialize)dataGridViewHistory).EndInit(); ((System.ComponentModel.ISupportInitialize)dataGridViewOffers).EndInit(); ResumeLayout(false); }
}

partial class PersonalOfferEditorForm
{
    private System.ComponentModel.IContainer components = null;
    private ComboBox comboBoxOfferKind;
    private TextBox textBoxOwnerPhone;
    private TextBox textBoxCode;
    private TextBox textBoxName;
    private TextBox textBoxDescription;
    private DateTimePicker dateTimeStart;
    private DateTimePicker dateTimeEnd;
    private ComboBox comboBoxDiscountType;
    private NumericUpDown numericDiscount;
    private ComboBox comboBoxBonusType;
    private NumericUpDown numericBonus;
    private ComboBox comboBoxApplicability;
    private ComboBox comboBoxProducts;
    private ComboBox comboBoxCategories;
    private NumericUpDown numericMinReceipt;
    private ComboBox comboBoxStatus;
    private Button buttonSave;

    protected override void Dispose(bool disposing) { if (disposing && (components != null)) components.Dispose(); base.Dispose(disposing); }

    private void InitializeComponent()
    {
        comboBoxOfferKind = new ComboBox();
        textBoxOwnerPhone = new TextBox();
        textBoxCode = new TextBox();
        textBoxName = new TextBox();
        textBoxDescription = new TextBox();
        dateTimeStart = new DateTimePicker();
        dateTimeEnd = new DateTimePicker();
        comboBoxDiscountType = new ComboBox();
        numericDiscount = new NumericUpDown();
        comboBoxBonusType = new ComboBox();
        numericBonus = new NumericUpDown();
        comboBoxApplicability = new ComboBox();
        comboBoxProducts = new ComboBox();
        comboBoxCategories = new ComboBox();
        numericMinReceipt = new NumericUpDown();
        comboBoxStatus = new ComboBox();
        buttonSave = new Button();
        ((System.ComponentModel.ISupportInitialize)numericDiscount).BeginInit();
        ((System.ComponentModel.ISupportInitialize)numericBonus).BeginInit();
        ((System.ComponentModel.ISupportInitialize)numericMinReceipt).BeginInit();
        SuspendLayout();

        int y = 18;
        void AddLabel(string text, int top) => Controls.Add(new Label { Text = text, Location = new Point(18, top), AutoSize = true });

        AddLabel("Тип", y);
        comboBoxOfferKind.Location = new Point(18, y + 18);
        comboBoxOfferKind.Size = new Size(180, 23);
        comboBoxOfferKind.DropDownStyle = ComboBoxStyle.DropDownList;
        Controls.Add(comboBoxOfferKind);
        y += 50;

        AddLabel("Статус", y);
        comboBoxStatus.Location = new Point(18, y + 18);
        comboBoxStatus.Size = new Size(180, 23);
        comboBoxStatus.DropDownStyle = ComboBoxStyle.DropDownList;
        Controls.Add(comboBoxStatus);
        y += 50;

        AddLabel("Телефон покупателя", y);
        textBoxOwnerPhone.Location = new Point(18, y + 18);
        textBoxOwnerPhone.Size = new Size(180, 23);
        Controls.Add(textBoxOwnerPhone);
        y += 50;

        AddLabel("Промокод купона", y);
        textBoxCode.Location = new Point(18, y + 18);
        textBoxCode.Size = new Size(180, 23);
        Controls.Add(textBoxCode);
        y += 50;

        AddLabel("Название", y);
        textBoxName.Location = new Point(18, y + 18);
        textBoxName.Size = new Size(340, 23);
        Controls.Add(textBoxName);
        y += 50;

        AddLabel("Описание", y);
        textBoxDescription.Location = new Point(18, y + 18);
        textBoxDescription.Size = new Size(340, 23);
        Controls.Add(textBoxDescription);
        y += 50;

        AddLabel("Дата начала", y);
        dateTimeStart.Location = new Point(18, y + 18);
        dateTimeStart.Size = new Size(180, 23);
        Controls.Add(dateTimeStart);
        y += 50;

        AddLabel("Дата окончания", y);
        dateTimeEnd.Location = new Point(18, y + 18);
        dateTimeEnd.Size = new Size(180, 23);
        Controls.Add(dateTimeEnd);
        y += 50;

        AddLabel("Тип скидки", y);
        comboBoxDiscountType.Location = new Point(18, y + 18);
        comboBoxDiscountType.Size = new Size(180, 23);
        comboBoxDiscountType.DropDownStyle = ComboBoxStyle.DropDownList;
        Controls.Add(comboBoxDiscountType);
        y += 50;

        AddLabel("Размер скидки", y);
        numericDiscount.Location = new Point(18, y + 18);
        numericDiscount.DecimalPlaces = 2;
        numericDiscount.Maximum = 100000;
        Controls.Add(numericDiscount);
        y += 50;

        AddLabel("Тип бонусов", y);
        comboBoxBonusType.Location = new Point(18, y + 18);
        comboBoxBonusType.Size = new Size(220, 23);
        comboBoxBonusType.DropDownStyle = ComboBoxStyle.DropDownList;
        Controls.Add(comboBoxBonusType);
        y += 50;

        AddLabel("Бонусы", y);
        numericBonus.Location = new Point(18, y + 18);
        numericBonus.DecimalPlaces = 2;
        numericBonus.Maximum = 100000;
        Controls.Add(numericBonus);
        y += 50;

        AddLabel("Применимость", y);
        comboBoxApplicability.Location = new Point(18, y + 18);
        comboBoxApplicability.Size = new Size(180, 23);
        comboBoxApplicability.DropDownStyle = ComboBoxStyle.DropDownList;
        Controls.Add(comboBoxApplicability);
        y += 50;

        AddLabel("Товар", y);
        comboBoxProducts.Location = new Point(18, y + 18);
        comboBoxProducts.Size = new Size(340, 23);
        comboBoxProducts.DropDownStyle = ComboBoxStyle.DropDownList;
        Controls.Add(comboBoxProducts);
        y += 50;

        AddLabel("Категория", y);
        comboBoxCategories.Location = new Point(18, y + 18);
        comboBoxCategories.Size = new Size(340, 23);
        comboBoxCategories.DropDownStyle = ComboBoxStyle.DropDownList;
        Controls.Add(comboBoxCategories);
        y += 50;

        AddLabel("Мин. сумма чека", y);
        numericMinReceipt.Location = new Point(18, y + 18);
        numericMinReceipt.DecimalPlaces = 2;
        numericMinReceipt.Maximum = 1000000;
        Controls.Add(numericMinReceipt);
        y += 60;

        buttonSave.Location = new Point(18, y);
        buttonSave.Size = new Size(340, 30);
        buttonSave.Text = "Сохранить";
        buttonSave.Click += buttonSave_Click;
        Controls.Add(buttonSave);

        ClientSize = new Size(390, y + 50);
        StartPosition = FormStartPosition.CenterParent;
        Text = "Акция или купон";
        ((System.ComponentModel.ISupportInitialize)numericDiscount).EndInit();
        ((System.ComponentModel.ISupportInitialize)numericBonus).EndInit();
        ((System.ComponentModel.ISupportInitialize)numericMinReceipt).EndInit();
        ResumeLayout(false);
        PerformLayout();
    }
}

partial class CouponPreviewForm
{
    private System.ComponentModel.IContainer components = null; private Label labelCode; private Label labelDescription; private Label labelExpires; private TextBox textBoxPreview;
    protected override void Dispose(bool disposing) { if (disposing && (components != null)) components.Dispose(); base.Dispose(disposing); }
    private void InitializeComponent() { labelCode = new Label(); labelDescription = new Label(); labelExpires = new Label(); textBoxPreview = new TextBox(); SuspendLayout(); Controls.Add(new Label { Text = "Код", Location = new Point(18, 18), AutoSize = true }); labelCode.Location = new Point(18, 38); labelCode.AutoSize = true; Controls.Add(labelCode); Controls.Add(new Label { Text = "Описание", Location = new Point(18, 68), AutoSize = true }); labelDescription.Location = new Point(18, 88); labelDescription.AutoSize = true; Controls.Add(labelDescription); Controls.Add(new Label { Text = "Действует до", Location = new Point(18, 118), AutoSize = true }); labelExpires.Location = new Point(18, 138); labelExpires.AutoSize = true; Controls.Add(labelExpires); textBoxPreview.Location = new Point(18, 170); textBoxPreview.Multiline = true; textBoxPreview.ReadOnly = true; textBoxPreview.Size = new Size(420, 180); Controls.Add(textBoxPreview); ClientSize = new Size(460, 370); StartPosition = FormStartPosition.CenterParent; Text = "Предпросмотр купона"; ResumeLayout(false); PerformLayout(); }
}

partial class OperationResultForm
{
    private System.ComponentModel.IContainer components = null; private Label labelResult; private Button buttonClose;
    protected override void Dispose(bool disposing) { if (disposing && (components != null)) components.Dispose(); base.Dispose(disposing); }
    private void InitializeComponent() { labelResult = new Label(); buttonClose = new Button(); SuspendLayout(); labelResult.Location = new Point(18, 20); labelResult.Size = new Size(340, 70); Controls.Add(labelResult); buttonClose.Location = new Point(18, 102); buttonClose.Size = new Size(340, 30); buttonClose.Text = "Закрыть"; buttonClose.Click += (_, __) => Close(); Controls.Add(buttonClose); ClientSize = new Size(380, 150); StartPosition = FormStartPosition.CenterParent; Text = "Результат"; ResumeLayout(false); }
}


partial class ManualOperationForm
{
    private System.ComponentModel.IContainer components = null; private Label labelCurrentCustomer; private TextBox textBoxPhone; private NumericUpDown numericDelta; private TextBox textBoxReason; private Button buttonApply;
    protected override void Dispose(bool disposing) { if (disposing && (components != null)) components.Dispose(); base.Dispose(disposing); }
    private void InitializeComponent() { labelCurrentCustomer = new Label(); textBoxPhone = new TextBox(); numericDelta = new NumericUpDown(); textBoxReason = new TextBox(); buttonApply = new Button(); ((System.ComponentModel.ISupportInitialize)numericDelta).BeginInit(); SuspendLayout(); labelCurrentCustomer.Location = new Point(18, 15); labelCurrentCustomer.Size = new Size(360, 20); Controls.Add(labelCurrentCustomer); Controls.Add(new Label { Text = "Телефон", Location = new Point(18, 48), AutoSize = true }); textBoxPhone.Location = new Point(18, 68); textBoxPhone.Size = new Size(220, 23); Controls.Add(textBoxPhone); Controls.Add(new Label { Text = "Изменение бонусов", Location = new Point(18, 103), AutoSize = true }); numericDelta.Location = new Point(18, 123); numericDelta.DecimalPlaces = 2; numericDelta.Minimum = -100000; numericDelta.Maximum = 100000; Controls.Add(numericDelta); Controls.Add(new Label { Text = "Причина", Location = new Point(18, 158), AutoSize = true }); textBoxReason.Location = new Point(18, 178); textBoxReason.Size = new Size(360, 23); Controls.Add(textBoxReason); buttonApply.Location = new Point(18, 218); buttonApply.Size = new Size(360, 30); buttonApply.Text = "Применить"; buttonApply.Click += buttonApply_Click; Controls.Add(buttonApply); ClientSize = new Size(400, 270); StartPosition = FormStartPosition.CenterParent; Text = "Ручная операция"; ((System.ComponentModel.ISupportInitialize)numericDelta).EndInit(); ResumeLayout(false); }
}
