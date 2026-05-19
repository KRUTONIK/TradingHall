using System.Diagnostics;
using System.Text;
using CashDeskDesktop.App.Api;
using CashDeskDesktop.App.Models;
using CashDeskDesktop.App.Services.Printing;

namespace CashDeskDesktop.App.Forms;

public enum SaleCompletedAction
{
    Close,
    NewReceipt
}

public sealed class SaleCompletedForm : Form
{
    private readonly CashDeskApiClient _api;
    private readonly IReceiptPrinterService _printerService;
    private readonly PrinterSettingsOptions _printerSettings;
    private readonly Label _saleStatusLabel = new();
    private readonly Label _syncStatusLabel = new();
    private readonly Label _fiscalLabel = new();
    private readonly RichTextBox _resultBox = new();

    public SaleCompletedForm(
        CashDeskApiClient api,
        LocalReceiptDto receipt,
        ConfirmReceiptResponse? confirmResponse,
        IReceiptPrinterService printerService,
        PrinterSettingsOptions printerSettings)
    {
        _api = api;
        _printerService = printerService;
        _printerSettings = printerSettings;
        UpdatedReceipt = receipt;
        ConfirmResponse = confirmResponse;

        Text = "Продажа завершена";
        StartPosition = FormStartPosition.CenterParent;
        Width = 980;
        Height = 560;
        MinimumSize = new Size(760, 460);

        BuildLayout();
        RefreshView();
    }

    public LocalReceiptDto UpdatedReceipt { get; private set; }
    public ConfirmReceiptResponse? ConfirmResponse { get; }
    public SaleCompletedAction SelectedAction { get; private set; } = SaleCompletedAction.Close;

    private void BuildLayout()
    {
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 190,
            ColumnCount = 2,
            Padding = new Padding(14)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        AddHeaderRow(header, "Локальный чек:", UpdatedReceipt.LocalReceiptId);
        AddHeaderRow(header, "Чек ERP:", UpdatedReceipt.ErpReceiptId.ToString());
        AddHeaderRow(header, "Итоговая сумма:", UpdatedReceipt.FinalAmount.ToString("0.00"));
        AddHeaderRow(header, "Оплачено:", UpdatedReceipt.PaidAmount.ToString("0.00"));
        AddHeaderRow(header, "Оплата:", TranslatePaymentType(UpdatedReceipt.PaymentType));

        _saleStatusLabel.Dock = DockStyle.Fill;
        _saleStatusLabel.TextAlign = ContentAlignment.MiddleLeft;
        header.Controls.Add(new Label { Text = "Статус:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 5);
        header.Controls.Add(_saleStatusLabel, 1, 5);

        _syncStatusLabel.Dock = DockStyle.Fill;
        _syncStatusLabel.TextAlign = ContentAlignment.MiddleLeft;
        header.Controls.Add(new Label { Text = "Синхронизация:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 6);
        header.Controls.Add(_syncStatusLabel, 1, 7);
        header.Controls.Add(new Label { Text = "Синхронизация:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 7);
        _fiscalLabel.Dock = DockStyle.Fill;
        _fiscalLabel.TextAlign = ContentAlignment.MiddleLeft;
        header.Controls.Add(new Label { Text = "Фискализация:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 6);
        header.Controls.Add(_fiscalLabel, 1, 6);

        _resultBox.Dock = DockStyle.Fill;
        _resultBox.ReadOnly = true;
        _resultBox.Font = new Font("Consolas", 10);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            Padding = new Padding(10),
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        buttons.Controls.Add(ActionButton("Фискализировать", FiscalizeAsync, 130));
        buttons.Controls.Add(ActionButton("Печать чека", PrintReceiptAsync, 120));
        buttons.Controls.Add(ActionButton("Товарная накладная", PrintInvoiceAsync, 155));
        buttons.Controls.Add(ActionButton("Отправить чек на email", SendReceiptEmailAsync, 180));
        buttons.Controls.Add(ActionButton("Отправить накладную на email", SendInvoiceEmailAsync, 210));
        buttons.Controls.Add(ActionButton("Новый чек", NewReceiptAsync, 110));
        buttons.Controls.Add(ActionButton("Закрыть", CloseOnlyAsync, 100));

        Controls.Add(_resultBox);
        Controls.Add(buttons);
        Controls.Add(header);
    }

    private static void AddHeaderRow(TableLayoutPanel panel, string caption, string value)
    {
        var row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        panel.Controls.Add(new Label { Text = caption, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, row);
        panel.Controls.Add(new Label { Text = value, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 1, row);
    }

    private Button ActionButton(string text, Func<Task> action, int width)
    {
        var button = new Button { Text = text, Width = width, Height = 38, Margin = new Padding(4) };
        button.Click += async (_, _) => await TryAsync(action);
        return button;
    }

    private async Task FiscalizeAsync()
    {
        var response = await _api.Fiscal.FiscalizeAsync(UpdatedReceipt.LocalReceiptId);
        UpdatedReceipt = response.Receipt;
        RefreshView();

        using var form = new ResultTextForm("Фискализация", CashDeskApiClient.ToPrettyText(response));
        form.ShowDialog(this);
    }

    private async Task PrintReceiptAsync()
    {
        var response = await _api.Fiscal.PrintAsync(UpdatedReceipt.LocalReceiptId);
        ShowPdfPrinterWarningIfNeeded();
        await _printerService.PrintReceiptAsync(
            ReceiptPrintModelFactory.FromReceipt(UpdatedReceipt),
            _printerSettings.GetPrinterName(),
            CancellationToken.None);

        MessageBox.Show("Чек отправлен в очередь печати", "Печать", MessageBoxButtons.OK, MessageBoxIcon.Information);

        using var form = new ResultTextForm(
            "Кассовый чек",
            string.IsNullOrWhiteSpace(response.ReceiptText)
                ? CashDeskApiClient.ToPrettyText(response)
                : response.ReceiptText);
        form.ShowDialog(this);
    }

    private async Task PrintInvoiceAsync()
    {
        var invoice = await _api.Invoice.CreateFromReceiptAsync(UpdatedReceipt.LocalReceiptId);
        var print = await _api.Invoice.PrintAsync(invoice.Invoice.InvoiceNumber);
        ShowPdfPrinterWarningIfNeeded();
        await _printerService.PrintInvoiceAsync(
            new InvoicePrintModel
            {
                InvoiceNumber = invoice.Invoice.InvoiceNumber,
                InvoiceText = print.InvoiceText
            },
            _printerSettings.GetPrinterName(),
            CancellationToken.None);

        MessageBox.Show("Накладная отправлена в очередь печати", "Печать", MessageBoxButtons.OK, MessageBoxIcon.Information);

        using var form = new ResultTextForm(
            "Товарная накладная",
            string.IsNullOrWhiteSpace(print.InvoiceText)
                ? CashDeskApiClient.ToPrettyText(print)
                : print.InvoiceText);
        form.ShowDialog(this);
    }

    private async Task SendReceiptEmailAsync()
    {
        using var emailForm = new SendEmailReceiptForm("Отправка PDF-чека на email");
        if (emailForm.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var response = await _api.Receipt.SendEmailAsync(
            UpdatedReceipt.LocalReceiptId,
            emailForm.CustomerEmail);

        if (!string.Equals(response.Status, "Sent", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(response.EmailResult.Status, "Sent", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Не удалось отправить PDF-документ: {response.EmailResult.ErrorMessage ?? response.Message}");
        }

        MessageBox.Show("PDF-чек отправлен на email", "Email", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task SendInvoiceEmailAsync()
    {
        using var emailForm = new SendEmailReceiptForm("Отправка PDF-накладной на email");
        if (emailForm.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var response = await _api.Receipt.SendInvoiceEmailAsync(
            UpdatedReceipt.LocalReceiptId,
            emailForm.CustomerEmail);

        if (!string.Equals(response.Status, "Sent", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(response.EmailResult.Status, "Sent", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Не удалось отправить PDF-документ: {response.EmailResult.ErrorMessage ?? response.Message}");
        }

        MessageBox.Show("Товарная накладная PDF отправлена на email", "Email", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private Task NewReceiptAsync()
    {
        SelectedAction = SaleCompletedAction.NewReceipt;
        DialogResult = DialogResult.OK;
        Close();
        return Task.CompletedTask;
    }

    private Task CloseOnlyAsync()
    {
        SelectedAction = SaleCompletedAction.Close;
        DialogResult = DialogResult.Cancel;
        Close();
        return Task.CompletedTask;
    }

    private void RefreshView()
    {
        _saleStatusLabel.Text = TranslateSaleStatus(UpdatedReceipt);
        _syncStatusLabel.Text = TranslateSyncStatus(UpdatedReceipt.SyncStatus);
        _syncStatusLabel.ForeColor = GetSyncStatusColor(UpdatedReceipt.SyncStatus);
        _fiscalLabel.Text = TranslateFiscalStatus(UpdatedReceipt.FiscalStatus);
        SetActionButtonState("Р¤РёСЃРєР°Р»РёР·РёСЂРѕРІР°С‚СЊ", CanFiscalize(UpdatedReceipt));
        _resultBox.Text = BuildConfirmText();
    }

    private string BuildConfirmText()
    {
        var builder = new StringBuilder();
        builder.AppendLine("Продажа завершена");
        builder.AppendLine();

        if (!string.IsNullOrWhiteSpace(ConfirmResponse?.Message))
        {
            builder.AppendLine(ConfirmResponse.Message);
            builder.AppendLine();
        }

        if (UpdatedReceipt.IsOfflineCreated && !string.Equals(UpdatedReceipt.SyncStatus, "Synced", StringComparison.OrdinalIgnoreCase))
        {
            builder.AppendLine("ERP недоступна. Чек оплачен и сохранён локально. Он будет отправлен в ERP после восстановления связи.");
            builder.AppendLine("Чек ожидает синхронизации с ERP.");
            builder.AppendLine();

            if (!CanFiscalize(UpdatedReceipt))
            {
                builder.AppendLine("Фискализация будет доступна после синхронизации с ERP.");
                builder.AppendLine();
            }
        }

        if (ConfirmResponse?.ErpResult is not null)
        {
            builder.AppendLine($"ERP статус: {ConfirmResponse.ErpResult.Status}");
            if (!string.IsNullOrWhiteSpace(ConfirmResponse.ErpResult.Message))
            {
                builder.AppendLine($"Сообщение ERP: {ConfirmResponse.ErpResult.Message}");
            }

            AppendCoupon(builder, ConfirmResponse.ErpResult.CouponPrint);

            if (ConfirmResponse.ErpResult.CouponPrints is not null)
            {
                foreach (var coupon in ConfirmResponse.ErpResult.CouponPrints)
                {
                    AppendCoupon(builder, coupon);
                }
            }
        }

        if (builder.Length == 0)
        {
            builder.AppendLine(CashDeskApiClient.ToPrettyText(ConfirmResponse));
        }

        return builder.ToString();
    }

    private static void AppendCoupon(StringBuilder builder, CouponPrintDto? coupon)
    {
        if (coupon is null)
        {
            return;
        }

        builder.AppendLine();
        builder.AppendLine("Купон:");
        builder.AppendLine($"Код: {coupon.CouponCode}");
        builder.AppendLine($"Описание: {coupon.Description}");
        builder.AppendLine($"Действует до: {coupon.ExpiresAt:yyyy-MM-dd HH:mm}");
    }

    private void ShowPdfPrinterWarningIfNeeded()
    {
        var warning = WindowsReceiptPrinterService.GetPrinterWarning(_printerSettings.GetPrinterNameForWarning());
        if (!string.IsNullOrWhiteSpace(warning))
        {
            MessageBox.Show(warning, "Печать", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void SetActionButtonState(string buttonText, bool enabled)
    {
        var isFiscalizeButton = buttonText.Contains("Р¤РёСЃРє", StringComparison.OrdinalIgnoreCase)
            || buttonText.Contains("Фискал", StringComparison.OrdinalIgnoreCase);

        foreach (var button in FindButtons(Controls))
        {
            if (string.Equals(button.Text, buttonText, StringComparison.Ordinal)
                || isFiscalizeButton && (button.Text.Contains("Фискал", StringComparison.OrdinalIgnoreCase)
                    || button.Text.Contains("Р¤РёСЃРє", StringComparison.OrdinalIgnoreCase)))
            {
                button.Enabled = enabled;
            }
        }
    }

    private static IEnumerable<Button> FindButtons(Control.ControlCollection controls)
    {
        foreach (Control control in controls)
        {
            if (control is Button button)
            {
                yield return button;
            }

            foreach (var child in FindButtons(control.Controls))
            {
                yield return child;
            }
        }
    }

    private async Task TryAsync(Func<Task> action)
    {
        try
        {
            UseWaitCursor = true;
            await action();
        }
        catch (ApiException ex)
        {
            MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            Console.WriteLine(ex);
            MessageBox.Show("Не удалось выполнить действие. Подробности выведены в Debug.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private static string TranslateSaleStatus(LocalReceiptDto receipt)
    {
        if (string.Equals(receipt.Status, "CompletedOffline", StringComparison.OrdinalIgnoreCase)
            || receipt.IsOfflineCreated && !string.Equals(receipt.SyncStatus, "Synced", StringComparison.OrdinalIgnoreCase))
        {
            return "Продажа завершена локально";
        }

        return TranslateReceiptStatus(receipt.Status);
    }

    private static string TranslateReceiptStatus(string? status)
    {
        return status switch
        {
            "Draft" => "Черновик",
            "ReadyForPayment" => "Готов к оплате",
            "PartiallyPaid" => "Частично оплачен",
            "Paid" => "Оплачен",
            "Confirmed" => "Подтверждён",
            "Fiscalized" => "Фискализирован",
            "RolledBack" => "Отменён",
            "SyncPending" => "Ждёт отправки",
            _ => status ?? "-"
        };
    }

    private static string TranslateSyncStatus(string? syncStatus)
    {
        return syncStatus switch
        {
            "Pending" => "Ожидает отправки в ERP",
            "Processing" => "Отправляется",
            "Synced" => "Синхронизировано",
            "Failed" => "Ошибка синхронизации, будет повтор",
            "NotRequired" => "Не требуется",
            _ => syncStatus ?? "-"
        };
    }

    private static Color GetSyncStatusColor(string? syncStatus)
    {
        return syncStatus switch
        {
            "Pending" => Color.DarkOrange,
            "Processing" => Color.DarkBlue,
            "Failed" => Color.DarkRed,
            "Synced" => Color.DarkGreen,
            _ => SystemColors.ControlText
        };
    }

    private static bool CanFiscalize(LocalReceiptDto receipt)
    {
        return !(receipt.IsOfflineCreated && !string.Equals(receipt.SyncStatus, "Synced", StringComparison.OrdinalIgnoreCase));
    }

    private static string TranslateFiscalStatus(string? status)
    {
        return status switch
        {
            "NotFiscalized" => "Не фискализирован",
            "Fiscalized" => "Фискализирован",
            "FiscalizationFailed" => "Ошибка фискализации",
            _ => status ?? "-"
        };
    }

    private static string TranslatePaymentType(string? paymentType)
    {
        return paymentType switch
        {
            "Cash" => "Наличные",
            "Card" => "Карта",
            "GiftCertificate" => "Сертификат",
            "Mixed" => "Смешанная оплата",
            _ => paymentType ?? "-"
        };
    }
}
