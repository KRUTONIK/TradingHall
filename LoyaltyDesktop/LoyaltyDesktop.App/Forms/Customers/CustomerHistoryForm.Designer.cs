namespace LoyaltyDesktop.App.Forms.Customers;

partial class CustomerHistoryForm
{
    private System.ComponentModel.IContainer components = null!;
    private TableLayoutPanel tableLayoutRoot = null!;
    private FlowLayoutPanel flowLayoutHeader = null!;
    private Label labelCustomer = null!;
    private Label labelFrom = null!;
    private DateTimePicker dateTimeHistoryFrom = null!;
    private Label labelTo = null!;
    private DateTimePicker dateTimeHistoryTo = null!;
    private Button buttonRefreshHistory = null!;
    private Label labelHistory = null!;
    private DataGridView dataGridViewHistory = null!;
    private Label labelOffers = null!;
    private DataGridView dataGridViewOffers = null!;
    private TextBox textBoxStatus = null!;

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
        flowLayoutHeader = new FlowLayoutPanel();
        labelCustomer = new Label();
        labelFrom = new Label();
        dateTimeHistoryFrom = new DateTimePicker();
        labelTo = new Label();
        dateTimeHistoryTo = new DateTimePicker();
        buttonRefreshHistory = new Button();
        labelHistory = new Label();
        dataGridViewHistory = new DataGridView();
        labelOffers = new Label();
        dataGridViewOffers = new DataGridView();
        textBoxStatus = new TextBox();
        tableLayoutRoot.SuspendLayout();
        flowLayoutHeader.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)dataGridViewHistory).BeginInit();
        ((System.ComponentModel.ISupportInitialize)dataGridViewOffers).BeginInit();
        SuspendLayout();

        tableLayoutRoot.ColumnCount = 1;
        tableLayoutRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        tableLayoutRoot.Controls.Add(labelCustomer, 0, 0);
        tableLayoutRoot.Controls.Add(flowLayoutHeader, 0, 1);
        tableLayoutRoot.Controls.Add(labelHistory, 0, 2);
        tableLayoutRoot.Controls.Add(dataGridViewHistory, 0, 3);
        tableLayoutRoot.Controls.Add(labelOffers, 0, 4);
        tableLayoutRoot.Controls.Add(dataGridViewOffers, 0, 5);
        tableLayoutRoot.Controls.Add(textBoxStatus, 0, 6);
        tableLayoutRoot.Dock = DockStyle.Fill;
        tableLayoutRoot.Padding = new Padding(12);
        tableLayoutRoot.RowCount = 7;
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 26F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 58F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 42F));
        tableLayoutRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
        Controls.Add(tableLayoutRoot);

        labelCustomer.Dock = DockStyle.Fill;
        labelCustomer.TextAlign = ContentAlignment.MiddleLeft;

        flowLayoutHeader.Dock = DockStyle.Fill;
        flowLayoutHeader.Controls.Add(labelFrom);
        flowLayoutHeader.Controls.Add(dateTimeHistoryFrom);
        flowLayoutHeader.Controls.Add(labelTo);
        flowLayoutHeader.Controls.Add(dateTimeHistoryTo);
        flowLayoutHeader.Controls.Add(buttonRefreshHistory);
        flowLayoutHeader.WrapContents = false;

        labelFrom.AutoSize = true;
        labelFrom.Margin = new Padding(0, 8, 6, 0);
        labelFrom.Text = "Период с";

        dateTimeHistoryFrom.Format = DateTimePickerFormat.Short;
        dateTimeHistoryFrom.Width = 120;

        labelTo.AutoSize = true;
        labelTo.Margin = new Padding(16, 8, 6, 0);
        labelTo.Text = "по";

        dateTimeHistoryTo.Format = DateTimePickerFormat.Short;
        dateTimeHistoryTo.Width = 120;

        buttonRefreshHistory.AutoSize = true;
        buttonRefreshHistory.Margin = new Padding(16, 0, 0, 0);
        buttonRefreshHistory.Text = "Обновить историю";
        buttonRefreshHistory.Click += buttonRefreshHistory_Click;

        labelHistory.Dock = DockStyle.Fill;
        labelHistory.Text = "История начислений и списаний";
        labelHistory.TextAlign = ContentAlignment.MiddleLeft;

        dataGridViewHistory.AllowUserToAddRows = false;
        dataGridViewHistory.AllowUserToDeleteRows = false;
        dataGridViewHistory.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        dataGridViewHistory.Dock = DockStyle.Fill;
        dataGridViewHistory.ReadOnly = true;
        dataGridViewHistory.SelectionMode = DataGridViewSelectionMode.FullRowSelect;

        labelOffers.Dock = DockStyle.Fill;
        labelOffers.Text = "Активные персональные предложения";
        labelOffers.TextAlign = ContentAlignment.MiddleLeft;

        dataGridViewOffers.AllowUserToAddRows = false;
        dataGridViewOffers.AllowUserToDeleteRows = false;
        dataGridViewOffers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        dataGridViewOffers.Dock = DockStyle.Fill;
        dataGridViewOffers.ReadOnly = true;
        dataGridViewOffers.SelectionMode = DataGridViewSelectionMode.FullRowSelect;

        textBoxStatus.Dock = DockStyle.Fill;
        textBoxStatus.Multiline = true;
        textBoxStatus.ReadOnly = true;
        textBoxStatus.ScrollBars = ScrollBars.Vertical;

        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(900, 620);
        MinimumSize = new Size(760, 520);
        StartPosition = FormStartPosition.CenterParent;
        Text = "История клиента";
        tableLayoutRoot.ResumeLayout(false);
        flowLayoutHeader.ResumeLayout(false);
        flowLayoutHeader.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)dataGridViewHistory).EndInit();
        ((System.ComponentModel.ISupportInitialize)dataGridViewOffers).EndInit();
        ResumeLayout(false);
    }
}
