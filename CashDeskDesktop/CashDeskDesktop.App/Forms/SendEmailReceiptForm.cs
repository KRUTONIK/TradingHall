namespace CashDeskDesktop.App.Forms;

public sealed class SendEmailReceiptForm : Form
{
    private readonly TextBox _emailBox = new();
    private readonly CheckBox _includeInvoiceBox = new();

    public SendEmailReceiptForm()
    {
        Text = "Отправка чека на email";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Width = 420;
        Height = 210;

        BuildLayout();
    }

    public string CustomerEmail => _emailBox.Text.Trim();
    public bool IncludeInvoice => _includeInvoiceBox.Checked;

    private void BuildLayout()
    {
        var emailLabel = new Label { Text = "Email покупателя", Left = 20, Top = 28, Width = 140 };
        _emailBox.Left = 170;
        _emailBox.Top = 24;
        _emailBox.Width = 210;
        _emailBox.PlaceholderText = "buyer@test.ru";

        _includeInvoiceBox.Text = "Приложить товарную накладную";
        _includeInvoiceBox.Left = 170;
        _includeInvoiceBox.Top = 65;
        _includeInvoiceBox.Width = 230;

        var sendButton = new Button { Text = "Отправить", Left = 170, Top = 110, Width = 110, Height = 34 };
        sendButton.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_emailBox.Text))
            {
                MessageBox.Show("Email покупателя не указан", "Email", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        };

        var cancelButton = new Button { Text = "Отмена", Left = 290, Top = 110, Width = 90, Height = 34 };
        cancelButton.Click += (_, _) => Close();

        Controls.AddRange([
            emailLabel,
            _emailBox,
            _includeInvoiceBox,
            sendButton,
            cancelButton
        ]);
    }
}
