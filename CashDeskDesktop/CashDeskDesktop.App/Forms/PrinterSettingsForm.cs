using CashDeskDesktop.App.Services.Printing;
using System.Drawing.Printing;

namespace CashDeskDesktop.App.Forms;

public sealed class PrinterSettingsForm : Form
{
    private readonly IReceiptPrinterService _printerService;
    private readonly PrinterSettingsStore _settingsStore;
    private readonly PrinterSettingsOptions _settings;
    private readonly CheckBox _useDefaultPrinterBox = new();
    private readonly ComboBox _printerBox = new();
    private readonly NumericUpDown _paperWidthBox = new();
    private readonly TextBox _fontNameBox = new();
    private readonly NumericUpDown _fontSizeBox = new();
    private readonly Label _printerWarningLabel = new();

    public PrinterSettingsForm(
        IReceiptPrinterService printerService,
        PrinterSettingsStore settingsStore,
        PrinterSettingsOptions settings)
    {
        _printerService = printerService;
        _settingsStore = settingsStore;
        _settings = settings;

        Text = "Настройки принтера";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Width = 520;
        Height = 380;

        BuildLayout();
        LoadPrinters();
    }

    private void BuildLayout()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 7,
            Padding = new Padding(14)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _useDefaultPrinterBox.Text = "Использовать принтер Windows по умолчанию";
        _useDefaultPrinterBox.Checked = _settings.UseDefaultWindowsPrinter;
        _useDefaultPrinterBox.Dock = DockStyle.Fill;
        _useDefaultPrinterBox.CheckedChanged += (_, _) => UpdateEnabledState();

        _printerBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _printerBox.Dock = DockStyle.Fill;
        _printerBox.SelectedIndexChanged += (_, _) => UpdatePrinterWarning();

        _paperWidthBox.Minimum = 100;
        _paperWidthBox.Maximum = 1000;
        _paperWidthBox.Value = Math.Clamp(_settings.PaperWidth, 100, 1000);
        _paperWidthBox.Dock = DockStyle.Left;

        _fontNameBox.Text = string.IsNullOrWhiteSpace(_settings.FontName) ? "Consolas" : _settings.FontName;
        _fontNameBox.Dock = DockStyle.Fill;

        _fontSizeBox.Minimum = 6;
        _fontSizeBox.Maximum = 18;
        _fontSizeBox.DecimalPlaces = 1;
        _fontSizeBox.Increment = 0.5m;
        _fontSizeBox.Value = Math.Clamp((decimal)_settings.FontSize, 6m, 18m);
        _fontSizeBox.Dock = DockStyle.Left;

        layout.Controls.Add(_useDefaultPrinterBox, 0, 0);
        layout.SetColumnSpan(_useDefaultPrinterBox, 2);
        AddRow(layout, 1, "Принтер:", _printerBox);
        AddRow(layout, 2, "Ширина бумаги:", _paperWidthBox);
        AddRow(layout, 3, "Шрифт:", _fontNameBox);
        AddRow(layout, 4, "Размер шрифта:", _fontSizeBox);

        _printerWarningLabel.Dock = DockStyle.Fill;
        _printerWarningLabel.ForeColor = Color.DarkOrange;
        _printerWarningLabel.TextAlign = ContentAlignment.MiddleLeft;
        layout.Controls.Add(_printerWarningLabel, 0, 5);
        layout.SetColumnSpan(_printerWarningLabel, 2);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };

        var saveButton = new Button { Text = "Сохранить", Width = 110, Height = 34 };
        saveButton.Click += (_, _) => SaveSettings();

        var checkButton = new Button { Text = "Проверить принтер", Width = 150, Height = 34 };
        checkButton.Click += async (_, _) => await CheckPrinterAsync();

        var testPrintButton = new Button { Text = "Проверить печать", Width = 150, Height = 34 };
        testPrintButton.Click += async (_, _) => await PrintTestPageAsync();

        var closeButton = new Button { Text = "Закрыть", Width = 100, Height = 34 };
        closeButton.Click += (_, _) => Close();

        buttons.Controls.Add(saveButton);
        buttons.Controls.Add(testPrintButton);
        buttons.Controls.Add(checkButton);
        buttons.Controls.Add(closeButton);
        layout.Controls.Add(buttons, 0, 6);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);
        UpdateEnabledState();
        UpdatePrinterWarning();
    }

    private static void AddRow(TableLayoutPanel layout, int row, string caption, Control control)
    {
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.Controls.Add(new Label
        {
            Text = caption,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, row);
        layout.Controls.Add(control, 1, row);
    }

    private void LoadPrinters()
    {
        _printerBox.Items.Clear();
        foreach (var printer in _printerService.GetInstalledPrinters())
        {
            _printerBox.Items.Add(printer);
        }

        if (!string.IsNullOrWhiteSpace(_settings.DefaultReceiptPrinterName)
            && _printerBox.Items.Contains(_settings.DefaultReceiptPrinterName))
        {
            _printerBox.SelectedItem = _settings.DefaultReceiptPrinterName;
        }
        else if (_printerBox.Items.Count > 0)
        {
            _printerBox.SelectedIndex = 0;
        }
    }

    private void UpdateEnabledState()
    {
        _printerBox.Enabled = !_useDefaultPrinterBox.Checked;
        UpdatePrinterWarning();
    }

    private void UpdatePrinterWarning()
    {
        _printerWarningLabel.Text = WindowsReceiptPrinterService.GetPrinterWarning(GetEffectivePrinterName()) ?? string.Empty;
    }

    private async Task CheckPrinterAsync()
    {
        try
        {
            await _printerService.CheckPrinterAsync(GetSelectedPrinterName(), CancellationToken.None);
            MessageBox.Show("Принтер доступен", "Принтер", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Принтер", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task PrintTestPageAsync()
    {
        try
        {
            var warning = WindowsReceiptPrinterService.GetPrinterWarning(GetEffectivePrinterName());
            if (!string.IsNullOrWhiteSpace(warning))
            {
                MessageBox.Show(warning, "Принтер", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            await _printerService.PrintTestPageAsync(GetSelectedPrinterName(), CancellationToken.None);
            MessageBox.Show("Тест печати отправлен в очередь", "Принтер", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Принтер", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void SaveSettings()
    {
        _settings.UseDefaultWindowsPrinter = _useDefaultPrinterBox.Checked;
        _settings.DefaultReceiptPrinterName = _printerBox.SelectedItem?.ToString();
        _settings.PaperWidth = (int)_paperWidthBox.Value;
        _settings.FontName = string.IsNullOrWhiteSpace(_fontNameBox.Text) ? "Consolas" : _fontNameBox.Text.Trim();
        _settings.FontSize = (float)_fontSizeBox.Value;

        _settingsStore.Save(_settings);
        MessageBox.Show("Настройки принтера сохранены", "Принтер", MessageBoxButtons.OK, MessageBoxIcon.Information);
        DialogResult = DialogResult.OK;
        Close();
    }

    private string? GetSelectedPrinterName()
    {
        return _useDefaultPrinterBox.Checked ? null : _printerBox.SelectedItem?.ToString();
    }

    private string? GetEffectivePrinterName()
    {
        return _useDefaultPrinterBox.Checked
            ? new PrinterSettings().PrinterName
            : _printerBox.SelectedItem?.ToString();
    }
}
