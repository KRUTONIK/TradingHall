using CashDeskDesktop.App.Services.Scale;

namespace CashDeskDesktop.App.Forms;

public sealed class WeightProductForm : Form
{
    private readonly IScaleClient _scaleClient;
    private readonly TextBox _weightBox = new();
    private readonly Button _applyButton = new();
    private readonly Label _statusLabel = new();

    public WeightProductForm(IScaleClient scaleClient, string productTitle)
    {
        _scaleClient = scaleClient;

        Text = "Взвешивание товара";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(500, 250);

        var titleLabel = new Label
        {
            Dock = DockStyle.Fill,
            Text = productTitle,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font(Font.FontFamily, 10, FontStyle.Bold)
        };

        _statusLabel.Dock = DockStyle.Fill;
        _statusLabel.Text = "Подключение к весам...";
        _statusLabel.ForeColor = Color.DarkOrange;
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;

        var weightLabel = new Label
        {
            Text = "Вес с весов",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _weightBox.Dock = DockStyle.Fill;
        _weightBox.ReadOnly = true;
        _weightBox.TextAlign = HorizontalAlignment.Right;

        _applyButton.Text = "Применить";
        _applyButton.Width = 110;
        _applyButton.Height = 36;
        _applyButton.Enabled = false;
        _applyButton.Click += (_, _) => ApplyWeight();

        var cancelButton = new Button
        {
            Width = 110,
            Height = 36,
            Text = "Отмена",
            DialogResult = DialogResult.Cancel
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 2,
            RowCount = 5
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        layout.Controls.Add(titleLabel, 0, 0);
        layout.SetColumnSpan(titleLabel, 2);
        layout.Controls.Add(_statusLabel, 0, 1);
        layout.SetColumnSpan(_statusLabel, 2);
        layout.Controls.Add(weightLabel, 0, 2);
        layout.Controls.Add(_weightBox, 1, 2);

        var buttonsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        buttonsPanel.Controls.Add(_applyButton);
        buttonsPanel.Controls.Add(cancelButton);
        layout.Controls.Add(buttonsPanel, 0, 4);
        layout.SetColumnSpan(buttonsPanel, 2);

        Controls.Add(layout);

        AcceptButton = _applyButton;
        CancelButton = cancelButton;
        Shown += async (_, _) => await ReadWeightAsync();
    }

    public decimal Weight { get; private set; }

    private async Task ReadWeightAsync()
    {
        try
        {
            _statusLabel.ForeColor = Color.DarkOrange;
            _statusLabel.Text = "Подключение к весам...";
            _applyButton.Enabled = false;

            if (!await _scaleClient.CheckConnectionAsync())
            {
                _statusLabel.ForeColor = Color.DarkRed;
                _statusLabel.Text = "Весы недоступны";
                MessageBox.Show(
                    "Весы недоступны. Проверьте, что запущен scale_simulator.py",
                    "Весы",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            var result = await _scaleClient.GetWeightAsync();
            if (result.Weight <= 0)
            {
                throw new ScaleClientException("Получен некорректный вес");
            }

            Weight = result.Weight;
            _weightBox.Text = Weight.ToString("0.000");
            _statusLabel.ForeColor = Color.DarkGreen;
            _statusLabel.Text = $"Полученный вес: {Weight:0.000} {result.Unit}";
            _applyButton.Enabled = true;
        }
        catch (ScaleClientException ex)
        {
            _statusLabel.ForeColor = Color.DarkRed;
            _statusLabel.Text = ex.Message;
            MessageBox.Show(ex.Message, "Весы", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            _statusLabel.ForeColor = Color.DarkRed;
            _statusLabel.Text = "Не удалось получить вес";
            MessageBox.Show($"Не удалось получить вес: {ex.Message}", "Весы", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ApplyWeight()
    {
        if (Weight <= 0)
        {
            MessageBox.Show("Сначала считайте вес", "Весы", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}
