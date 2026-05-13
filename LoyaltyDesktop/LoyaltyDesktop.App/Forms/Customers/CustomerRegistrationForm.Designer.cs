namespace LoyaltyDesktop.App.Forms.Customers;
partial class CustomerRegistrationForm
{
    private System.ComponentModel.IContainer components = null; private TextBox textBoxPhone; private TextBox textBoxName; private Button buttonRegister;
    protected override void Dispose(bool disposing) { if (disposing && (components != null)) components.Dispose(); base.Dispose(disposing); }
    private void InitializeComponent() { textBoxPhone = new TextBox(); textBoxName = new TextBox(); buttonRegister = new Button(); SuspendLayout(); Controls.Add(new Label { Text = "Телефон", Location = new Point(18, 18), AutoSize = true }); textBoxPhone.Location = new Point(18, 36); textBoxPhone.Size = new Size(250, 23); Controls.Add(textBoxPhone); Controls.Add(new Label { Text = "Имя", Location = new Point(18, 70), AutoSize = true }); textBoxName.Location = new Point(18, 88); textBoxName.Size = new Size(250, 23); Controls.Add(textBoxName); buttonRegister.Location = new Point(18, 126); buttonRegister.Size = new Size(250, 30); buttonRegister.Text = "Зарегистрировать"; buttonRegister.Click += buttonRegister_Click; Controls.Add(buttonRegister); ClientSize = new Size(290, 176); StartPosition = FormStartPosition.CenterParent; Text = "Регистрация"; ResumeLayout(false); PerformLayout(); }
}
