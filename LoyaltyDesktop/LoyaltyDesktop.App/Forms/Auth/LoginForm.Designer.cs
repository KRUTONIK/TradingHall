namespace LoyaltyDesktop.App.Forms.Auth;

partial class LoginForm
{
    private System.ComponentModel.IContainer components = null;
    private TextBox textBoxLogin;
    private TextBox textBoxPassword;
    private Button buttonLogin;
    protected override void Dispose(bool disposing) { if (disposing && (components != null)) components.Dispose(); base.Dispose(disposing); }
    private void InitializeComponent()
    {
        textBoxLogin = new TextBox(); textBoxPassword = new TextBox(); buttonLogin = new Button();
        SuspendLayout();
        Controls.Add(new Label { Text = "Логин", Location = new Point(20, 18), AutoSize = true });
        textBoxLogin.Location = new Point(20, 36); textBoxLogin.Size = new Size(250, 23); Controls.Add(textBoxLogin);
        Controls.Add(new Label { Text = "Пароль", Location = new Point(20, 70), AutoSize = true });
        textBoxPassword.Location = new Point(20, 88); textBoxPassword.PasswordChar = '*'; textBoxPassword.Size = new Size(250, 23); Controls.Add(textBoxPassword);
        buttonLogin.Location = new Point(20, 128); buttonLogin.Size = new Size(250, 30); buttonLogin.Text = "Войти"; buttonLogin.Click += buttonLogin_Click; Controls.Add(buttonLogin);
        ClientSize = new Size(300, 180); StartPosition = FormStartPosition.CenterScreen; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; Text = "Вход";
        ResumeLayout(false); PerformLayout();
    }
}
