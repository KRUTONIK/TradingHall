namespace LoyaltyDesktop.App.Forms.Customers;

partial class ManualOperationForm
{
    private System.ComponentModel.IContainer components = null!;
    private TableLayoutPanel tableLayoutRoot = null!;
    private Label labelCurrentCustomer = null!;
    private TextBox textBoxPhone = null!;
    private NumericUpDown numericDelta = null!;
    private TextBox textBoxReason = null!;
    private Button buttonApply = null!;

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
        labelCurrentCustomer = new Label();
        textBoxPhone = new TextBox();
        numericDelta = new NumericUpDown();
        textBoxReason = new TextBox();
        buttonApply = new Button();
        tableLayoutRoot.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)numericDelta).BeginInit();
        SuspendLayout();

        tableLayoutRoot.ColumnCount = 1;
        tableLayoutRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        tableLayoutRoot.Controls.Add(labelCurrentCustomer, 0, 0);
        tableLayoutRoot.Controls.Add(new Label { Text = "Телефон", Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft }, 0, 1);
        tableLayoutRoot.Controls.Add(textBoxPhone, 0, 2);
        tableLayoutRoot.Controls.Add(new Label { Text = "Изменение бонусов", Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft }, 0, 3);
        tableLayoutRoot.Controls.Add(numericDelta, 0, 4);
        tableLayoutRoot.Controls.Add(new Label { Text = "Причина", Dock = DockStyle.Fill, TextAlign = ContentAlignment.BottomLeft }, 0, 5);
        tableLayoutRoot.Controls.Add(textBoxReason, 0, 6);
        tableLayoutRoot.Controls.Add(buttonApply, 0, 7);
        tableLayoutRoot.Dock = DockStyle.Fill;
        tableLayoutRoot.Padding = new Padding(18);
        tableLayoutRoot.RowCount = 8;
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 64F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
        Controls.Add(tableLayoutRoot);

        labelCurrentCustomer.Dock = DockStyle.Fill;
        labelCurrentCustomer.TextAlign = ContentAlignment.MiddleLeft;
        textBoxPhone.Dock = DockStyle.Fill;

        numericDelta.DecimalPlaces = 2;
        numericDelta.Dock = DockStyle.Fill;
        numericDelta.Minimum = -100000;
        numericDelta.Maximum = 100000;

        textBoxReason.Dock = DockStyle.Fill;
        textBoxReason.MaxLength = 250;
        textBoxReason.Multiline = true;
        textBoxReason.ScrollBars = ScrollBars.Vertical;

        buttonApply.Dock = DockStyle.Fill;
        buttonApply.Text = "Применить";
        buttonApply.Click += buttonApply_Click;

        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(430, 320);
        MinimumSize = new Size(380, 300);
        StartPosition = FormStartPosition.CenterParent;
        Text = "Ручная операция";
        tableLayoutRoot.ResumeLayout(false);
        tableLayoutRoot.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)numericDelta).EndInit();
        ResumeLayout(false);
    }
}
