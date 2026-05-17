using CashDeskDesktop.App.Services.Scale;

namespace CashDeskDesktop.App.Forms;

public sealed class WeightProductForm : Form
{
    private readonly IScaleService _scaleService;
    private readonly TextBox _weightBox = new();
    private readonly Button _applyButton = new();

    public WeightProductForm(IScaleService scaleService, string productTitle)
    {
        _scaleService = scaleService;

        Text = "Имитация весов";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Width = 420;
        Height = 230;


        var titleLabel = new Label
        {
            Left = 20,
            Top = 20,
            Width = 360,
            Text = productTitle
        };

        var weightLabel = new Label
        {
            Left = 20,
            Top = 62,
            Width = 130,
            Text = "Вес с весов"
        };

        _weightBox.Left = 160;
        _weightBox.Top = 58;
        _weightBox.Width = 120;
        _weightBox.ReadOnly = true;

        var readButton = new Button
        {
            Left = 20,
            Top = 105,
            Width = 115,
            Height = 36,
            Text = "Считать вес"
        };
        readButton.Click += async (_, _) => await ReadWeightAsync();

        _applyButton.Left = 145;
        _applyButton.Top = 105;
        _applyButton.Width = 105;
        _applyButton.Height = 36;
        _applyButton.Text = "Применить";
        _applyButton.Click += (_, _) => ApplyWeight();

        var cancelButton = new Button
        {
            Left = 260,
            Top = 105,
            Width = 90,
            Height = 36,
            Text = "Отмена",
            DialogResult = DialogResult.Cancel
        };

        Controls.AddRange(new Control[]
        {
            titleLabel,
            weightLabel,
            _weightBox,
            readButton,
            _applyButton,
            cancelButton
        });

        AcceptButton = _applyButton;
        CancelButton = cancelButton;
    }

    public decimal Weight { get; private set; }

    private async Task ReadWeightAsync()
    {
        if (!_scaleService.CheckConnection())
        {
            MessageBox.Show("Весы сейчас недоступны", "Весы", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Weight = await _scaleService.ReadWeightAsync();
        _weightBox.Text = Weight.ToString("0.000");
        MessageBox.Show("Вес считан с весов", "Весы", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
