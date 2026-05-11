using CashDeskDesktop.App.Api;
using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Forms;

public sealed class LoginForm : Form
{
    private readonly CashDeskApiClient _apiClient;
    private readonly TextBox _loginBox = new();
    private readonly TextBox _passwordBox = new();
    private readonly Button _loginButton = new();

    public LoginForm(CashDeskApiClient apiClient)
    {
        _apiClient = apiClient;
        Text = "Вход кассира";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Width = 420;
        Height = 270;

        BuildLayout();
    }

    public LoginResponse? LoginResponse { get; private set; }

    private void BuildLayout()
    {
        var title = new Label
        {
            Text = "CashDesk клиент",
            Font = new Font(Font.FontFamily, 16, FontStyle.Bold),
            AutoSize = true,
            Left = 24,
            Top = 20
        };

        var loginLabel = new Label { Text = "Логин", Left = 24, Top = 75, Width = 120 };
        _loginBox.Left = 145;
        _loginBox.Top = 70;
        _loginBox.Width = 220;
        _loginBox.Text = "cashier";

        var passwordLabel = new Label { Text = "Пароль", Left = 24, Top = 115, Width = 120 };
        _passwordBox.Left = 145;
        _passwordBox.Top = 110;
        _passwordBox.Width = 220;
        _passwordBox.PasswordChar = '*';
        _passwordBox.Text = "cashier123";

        var hint = new Label
        {
            Text = "Тест: cashier / cashier123 или manager / manager123",
            Left = 24,
            Top = 150,
            Width = 340,
            ForeColor = Color.DimGray
        };

        _loginButton.Text = "Войти";
        _loginButton.Left = 145;
        _loginButton.Top = 180;
        _loginButton.Width = 220;
        _loginButton.Height = 34;
        _loginButton.Click += LoginButton_Click;

        AcceptButton = _loginButton;
        Controls.AddRange([title, loginLabel, _loginBox, passwordLabel, _passwordBox, hint, _loginButton]);
    }

    private async void LoginButton_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_loginBox.Text) || string.IsNullOrWhiteSpace(_passwordBox.Text))
        {
            MessageBox.Show("Введите логин и пароль.", "Вход", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            _loginButton.Enabled = false;
            LoginResponse = await _apiClient.Auth.LoginAsync(_loginBox.Text.Trim(), _passwordBox.Text);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch
        {
            MessageBox.Show(
                "Не получилось войти. Проверьте логин и пароль.",
                "Вход",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        finally
        {
            _loginButton.Enabled = true;
        }
    }
}
