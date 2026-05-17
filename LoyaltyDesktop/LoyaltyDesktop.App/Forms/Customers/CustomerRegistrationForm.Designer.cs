namespace LoyaltyDesktop.App.Forms.Customers;

partial class CustomerRegistrationForm
{
    private System.ComponentModel.IContainer components = null!;
    private TableLayoutPanel tableLayoutRoot = null!;
    private TextBox textBoxPhone = null!;
    private TextBox textBoxName = null!;
    private Button buttonRegister = null!;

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
        textBoxPhone = new TextBox();
        textBoxName = new TextBox();
        buttonRegister = new Button();
        tableLayoutRoot.SuspendLayout();
        SuspendLayout();

        tableLayoutRoot.ColumnCount = 1;
        tableLayoutRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        tableLayoutRoot.Controls.Add(new Label { Text = "Телефон", Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft }, 0, 0);
        tableLayoutRoot.Controls.Add(textBoxPhone, 0, 1);
        tableLayoutRoot.Controls.Add(new Label { Text = "Имя", Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft }, 0, 2);
        tableLayoutRoot.Controls.Add(textBoxName, 0, 3);
        tableLayoutRoot.Controls.Add(buttonRegister, 0, 4);
        tableLayoutRoot.Dock = DockStyle.Fill;
        tableLayoutRoot.Padding = new Padding(18);
        tableLayoutRoot.RowCount = 5;
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
        Controls.Add(tableLayoutRoot);

        textBoxPhone.Dock = DockStyle.Fill;
        textBoxName.Dock = DockStyle.Fill;
        textBoxName.MaxLength = 120;

        buttonRegister.Dock = DockStyle.Fill;
        buttonRegister.Text = "Зарегистрировать";
        buttonRegister.Click += buttonRegister_Click;

        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(330, 190);
        MinimumSize = new Size(310, 190);
        StartPosition = FormStartPosition.CenterParent;
        Text = "Регистрация";
        tableLayoutRoot.ResumeLayout(false);
        tableLayoutRoot.PerformLayout();
        ResumeLayout(false);
    }
}
