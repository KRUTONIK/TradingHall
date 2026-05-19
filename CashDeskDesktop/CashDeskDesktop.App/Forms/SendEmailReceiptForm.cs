using System.Text.RegularExpressions;

namespace CashDeskDesktop.App.Forms;

public sealed class SendEmailReceiptForm : Form
{
    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly TextBox _emailBox = new();

    public SendEmailReceiptForm(string title)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Width = 420;
        Height = 170;

        BuildLayout();
    }

    public string CustomerEmail => _emailBox.Text.Trim();

    private void BuildLayout()
    {
        var emailLabel = new Label { Text = "Email покупателя", Left = 20, Top = 28, Width = 140 };
        _emailBox.Left = 170;
        _emailBox.Top = 24;
        _emailBox.Width = 210;
        _emailBox.PlaceholderText = "buyer@test.ru";

        var sendButton = new Button { Text = "Отправить", Left = 170, Top = 70, Width = 110, Height = 34 };
        sendButton.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_emailBox.Text))
            {
                MessageBox.Show("Введите email покупателя", "Email", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!EmailRegex.IsMatch(_emailBox.Text.Trim()))
            {
                MessageBox.Show("Некорректный email", "Email", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        };

        var cancelButton = new Button { Text = "Отмена", Left = 290, Top = 70, Width = 90, Height = 34 };
        cancelButton.Click += (_, _) => Close();

        Controls.AddRange([
            emailLabel,
            _emailBox,
            sendButton,
            cancelButton
        ]);
    }
}
