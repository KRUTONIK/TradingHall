namespace CashDeskDesktop.App.Forms;

public sealed class CustomerDiscountForm : Form
{
    private readonly TextBox _phoneBox = new();
    private readonly NumericUpDown _bonusesBox = new();

    public CustomerDiscountForm()
    {
        Text = "Программа лояльности";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Width = 430;
        Height = 260;

        BuildLayout();
    }

    public string? CustomerPhone { get; private set; }
    public decimal RequestedBonuses { get; private set; }

    private void BuildLayout()
    {
        var title = new Label
        {
            Text = "Покупатель хочет использовать программу лояльности?",
            Left = 20,
            Top = 20,
            Width = 370,
            Height = 34,
            Font = new Font(Font.FontFamily, 10, FontStyle.Bold)
        };

        var phoneLabel = new Label { Text = "Телефон покупателя", Left = 20, Top = 72, Width = 150 };
        _phoneBox.Left = 185;
        _phoneBox.Top = 68;
        _phoneBox.Width = 200;
        _phoneBox.PlaceholderText = "79990001122";

        var bonusesLabel = new Label { Text = "Бонусы к списанию", Left = 20, Top = 112, Width = 150 };
        _bonusesBox.Left = 185;
        _bonusesBox.Top = 108;
        _bonusesBox.Width = 200;
        _bonusesBox.Maximum = 1_000_000;
        _bonusesBox.DecimalPlaces = 2;

        var applyButton = new Button { Text = "Применить скидки", Left = 185, Top = 158, Width = 200, Height = 34 };
        applyButton.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_phoneBox.Text))
            {
                MessageBox.Show(
                    "Введите номер телефона или выберите вариант без скидок",
                    "Скидки",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            CustomerPhone = _phoneBox.Text.Trim();
            RequestedBonuses = _bonusesBox.Value;
            DialogResult = DialogResult.OK;
            Close();
        };

        var noDiscountButton = new Button { Text = "Без скидок", Left = 20, Top = 158, Width = 140, Height = 34 };
        noDiscountButton.Click += (_, _) =>
        {
            CustomerPhone = null;
            RequestedBonuses = 0m;
            DialogResult = DialogResult.OK;
            Close();
        };

        Controls.AddRange([
            title,
            phoneLabel,
            _phoneBox,
            bonusesLabel,
            _bonusesBox,
            noDiscountButton,
            applyButton
        ]);
    }
}
