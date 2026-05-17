using CashDeskDesktop.App.Models;
using CashDeskDesktop.App.Services.Printing;

namespace CashDeskDesktop.App.Forms;

public sealed class ReceiptDetailsForm : Form
{
    private readonly LocalReceiptDto _receipt;
    private readonly IReceiptPrinterService _printerService;
    private readonly PrinterSettingsOptions _printerSettings;

    public ReceiptDetailsForm(
        LocalReceiptDto receipt,
        IReceiptPrinterService printerService,
        PrinterSettingsOptions printerSettings)
    {
        _receipt = receipt;
        _printerService = printerService;
        _printerSettings = printerSettings;

        Text = "Детали чека";
        StartPosition = FormStartPosition.CenterParent;
        Width = 800;
        Height = 580;

        var info = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            Dock = DockStyle.Top,
            Height = 130,
            Font = new Font("Consolas", 10),
            Text =
                $"Локальный чек: {receipt.LocalReceiptId}{Environment.NewLine}" +
                $"ERP чек: {receipt.ErpReceiptId}{Environment.NewLine}" +
                $"Статус: {receipt.Status}{Environment.NewLine}" +
                $"Синхронизация: {receipt.SyncStatus}{Environment.NewLine}" +
                $"Фискализация: {receipt.FiscalStatus}{Environment.NewLine}" +
                $"Итого: {receipt.FinalAmount:0.00}; оплачено: {receipt.PaidAmount:0.00} ({receipt.PaymentType ?? "нет"})"
        };

        var itemsGrid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AutoGenerateColumns = true,
            DataSource = receipt.Items
        };

        var paymentsGrid = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AutoGenerateColumns = true,
            DataSource = receipt.Payments.Select(x => new
            {
                Способ = FormatPaymentType(x),
                Зачтено = x.Amount,
                Получено = x.ReceivedAmount,
                Сдача = x.ChangeAmount,
                КодСертификата = x.CertificateCode,
                Сгорело = x.BurnedAmount,
                Время = x.PaidAt.ToLocalTime()
            }).ToList()
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        layout.Controls.Add(info, 0, 0);
        layout.Controls.Add(itemsGrid, 0, 1);
        layout.Controls.Add(paymentsGrid, 0, 2);
        layout.Controls.Add(BuildButtons(), 0, 3);

        Controls.Add(layout);
    }

    private Control BuildButtons()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8),
            WrapContents = false
        };

        var closeButton = new Button { Text = "Закрыть", Width = 100, Height = 34 };
        closeButton.Click += (_, _) => Close();

        var printButton = new Button { Text = "Печать чека", Width = 130, Height = 34 };
        printButton.Click += async (_, _) => await PrintReceiptAsync();

        panel.Controls.Add(closeButton);
        panel.Controls.Add(printButton);

        return panel;
    }

    private async Task PrintReceiptAsync()
    {
        if (!CanPrintReceipt(_receipt))
        {
            MessageBox.Show("Печать доступна только после оплаты", "Печать", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        try
        {
            ShowPdfPrinterWarningIfNeeded();
            await _printerService.PrintReceiptAsync(
                ReceiptPrintModelFactory.FromReceipt(_receipt),
                _printerSettings.GetPrinterName(),
                CancellationToken.None);

            MessageBox.Show("Чек отправлен в очередь печати", "Печать", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Печать", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ShowPdfPrinterWarningIfNeeded()
    {
        var warning = WindowsReceiptPrinterService.GetPrinterWarning(_printerSettings.GetPrinterNameForWarning());
        if (!string.IsNullOrWhiteSpace(warning))
        {
            MessageBox.Show(warning, "Печать", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private static string FormatPaymentType(LocalReceiptPaymentDto payment)
    {
        if (string.Equals(payment.PaymentType, "GiftCertificate", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(payment.CertificateCode))
        {
            return $"Сертификат {payment.CertificateCode}";
        }

        return payment.PaymentType switch
        {
            "Cash" => "Наличные",
            "Card" => "Карта",
            "GiftCertificate" => "Сертификат",
            "Mixed" => "Смешанная оплата",
            _ => payment.PaymentType
        };
    }

    private static bool CanPrintReceipt(LocalReceiptDto receipt)
    {
        return receipt.Status is "Paid" or "Confirmed" or "Fiscalized" or "Synced";
    }
}
