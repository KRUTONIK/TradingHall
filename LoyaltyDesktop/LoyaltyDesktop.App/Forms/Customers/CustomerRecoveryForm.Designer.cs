namespace LoyaltyDesktop.App.Forms.Customers;

partial class CustomerRecoveryForm
{
    private System.ComponentModel.IContainer components = null!;
    private TableLayoutPanel tableLayoutRoot = null!;
    private TextBox textBoxOldPhone = null!;
    private TextBox textBoxName = null!;
    private TextBox textBoxNewPhone = null!;
    private TextBox textBoxCode = null!;
    private Button buttonRequestCode = null!;
    private Button buttonConfirm = null!;
    private Label labelStatus = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components is not null)
        {
            components.Dispose();
        }

        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        tableLayoutRoot = new TableLayoutPanel();
        textBoxOldPhone = new TextBox();
        textBoxName = new TextBox();
        textBoxNewPhone = new TextBox();
        textBoxCode = new TextBox();
        buttonRequestCode = new Button();
        buttonConfirm = new Button();
        labelStatus = new Label();
        tableLayoutRoot.SuspendLayout();
        SuspendLayout();

        tableLayoutRoot.ColumnCount = 1;
        tableLayoutRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        tableLayoutRoot.Controls.Add(new Label { Text = "Старый номер", Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft }, 0, 0);
        tableLayoutRoot.Controls.Add(textBoxOldPhone, 0, 1);
        tableLayoutRoot.Controls.Add(new Label { Text = "Имя", Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft }, 0, 2);
        tableLayoutRoot.Controls.Add(textBoxName, 0, 3);
        tableLayoutRoot.Controls.Add(new Label { Text = "Новый номер", Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft }, 0, 4);
        tableLayoutRoot.Controls.Add(textBoxNewPhone, 0, 5);
        tableLayoutRoot.Controls.Add(buttonRequestCode, 0, 6);
        tableLayoutRoot.Controls.Add(new Label { Text = "Код подтверждения", Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft }, 0, 7);
        tableLayoutRoot.Controls.Add(textBoxCode, 0, 8);
        tableLayoutRoot.Controls.Add(buttonConfirm, 0, 9);
        tableLayoutRoot.Controls.Add(labelStatus, 0, 10);
        tableLayoutRoot.Dock = DockStyle.Fill;
        tableLayoutRoot.Padding = new Padding(18);
        tableLayoutRoot.RowCount = 11;
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        Controls.Add(tableLayoutRoot);

        textBoxOldPhone.Dock = DockStyle.Fill;
        textBoxName.Dock = DockStyle.Fill;
        textBoxName.MaxLength = 120;
        textBoxNewPhone.Dock = DockStyle.Fill;
        textBoxCode.Dock = DockStyle.Fill;

        buttonRequestCode.Dock = DockStyle.Fill;
        buttonRequestCode.Text = "Запросить SMS-код";
        buttonRequestCode.Click += buttonRequestCode_Click;

        buttonConfirm.Dock = DockStyle.Fill;
        buttonConfirm.Text = "Подтвердить";
        buttonConfirm.Click += buttonConfirm_Click;

        labelStatus.Dock = DockStyle.Fill;

        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(340, 390);
        MinimumSize = new Size(320, 360);
        StartPosition = FormStartPosition.CenterParent;
        Text = "Восстановление доступа";
        tableLayoutRoot.ResumeLayout(false);
        tableLayoutRoot.PerformLayout();
        ResumeLayout(false);
    }
}
