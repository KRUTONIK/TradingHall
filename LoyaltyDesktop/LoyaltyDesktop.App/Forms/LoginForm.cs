using LoyaltyDesktop.Core;

namespace LoyaltyDesktop.App.Forms;

public partial class LoginForm : Form
{
    private readonly AuthenticationService _authenticationService;
    public LoginForm(AuthenticationService authenticationService)
    {
        _authenticationService = authenticationService;
        InitializeComponent();
    }

    private async void buttonLogin_Click(object sender, EventArgs e)
    {
        try
        {
            await _authenticationService.LoginAsync(textBoxLogin.Text.Trim(), textBoxPassword.Text, CancellationToken.None);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            UiErrorHelper.ShowError(this, ex, "Ошибка входа");
        }
    }
}
