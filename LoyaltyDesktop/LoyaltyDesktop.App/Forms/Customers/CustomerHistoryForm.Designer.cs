namespace LoyaltyDesktop.App.Forms.Customers;

partial class CustomerHistoryForm
{
    private System.ComponentModel.IContainer components = null; private Label labelCustomer; private DataGridView dataGridViewHistory; private DataGridView dataGridViewOffers;
    protected override void Dispose(bool disposing) { if (disposing && (components != null)) components.Dispose(); base.Dispose(disposing); }
    private void InitializeComponent() { labelCustomer = new Label(); dataGridViewHistory = new DataGridView(); dataGridViewOffers = new DataGridView(); ((System.ComponentModel.ISupportInitialize)dataGridViewHistory).BeginInit(); ((System.ComponentModel.ISupportInitialize)dataGridViewOffers).BeginInit(); SuspendLayout(); labelCustomer.Location = new Point(12, 10); labelCustomer.Size = new Size(730, 20); Controls.Add(labelCustomer); dataGridViewHistory.Location = new Point(12, 40); dataGridViewHistory.Size = new Size(760, 180); dataGridViewHistory.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; Controls.Add(dataGridViewHistory); dataGridViewOffers.Location = new Point(12, 236); dataGridViewOffers.Size = new Size(760, 200); dataGridViewOffers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; Controls.Add(dataGridViewOffers); ClientSize = new Size(784, 450); StartPosition = FormStartPosition.CenterParent; Text = "История клиента"; ((System.ComponentModel.ISupportInitialize)dataGridViewHistory).EndInit(); ((System.ComponentModel.ISupportInitialize)dataGridViewOffers).EndInit(); ResumeLayout(false); }
}
