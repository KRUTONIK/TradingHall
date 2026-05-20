namespace LoyaltyDesktop.App.Forms.Offers;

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
        textBoxOwnerPhone.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Controls.Add(textBoxOwnerPhone);
        y += 50;

        AddLabel("Промокод купона", y);
        textBoxCode.Location = new Point(18, y + 18);
        textBoxCode.Size = new Size(180, 23);
        textBoxCode.MaxLength = 40;
        textBoxCode.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Controls.Add(textBoxCode);
        y += 50;

        AddLabel("Название *", y);
        textBoxName.Location = new Point(18, y + 18);
        textBoxName.Size = new Size(380, 23);
        textBoxName.MaxLength = 120;
        textBoxName.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Controls.Add(textBoxName);
        y += 50;

        AddLabel("Описание *", y);
        textBoxDescription.Location = new Point(18, y + 18);
        textBoxDescription.Size = new Size(380, 23);
        textBoxDescription.MaxLength = 500;
        textBoxDescription.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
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
        comboBoxProducts.Size = new Size(380, 23);
        comboBoxProducts.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        comboBoxProducts.DropDownStyle = ComboBoxStyle.DropDownList;
        Controls.Add(comboBoxProducts);
        y += 50;

        AddLabel("Категория", y);
        comboBoxCategories.Location = new Point(18, y + 18);
        comboBoxCategories.Size = new Size(380, 23);
        comboBoxCategories.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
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
        buttonSave.Size = new Size(380, 30);
        buttonSave.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        buttonSave.Text = "Сохранить";
        buttonSave.Click += buttonSave_Click;
        Controls.Add(buttonSave);

        AutoScroll = true;
        MinimumSize = new Size(430, 560);
        ClientSize = new Size(430, y + 50);
        StartPosition = FormStartPosition.CenterParent;
        Text = "Акция или купон";
        ((System.ComponentModel.ISupportInitialize)numericDiscount).EndInit();
        ((System.ComponentModel.ISupportInitialize)numericBonus).EndInit();
        ((System.ComponentModel.ISupportInitialize)numericMinReceipt).EndInit();
        ResumeLayout(false);
        PerformLayout();
    }
}
