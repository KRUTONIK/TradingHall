using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Forms;

public sealed class CalculationResultForm : Form
{
    public CalculationResultForm(LocalReceiptDto receipt, CalculateReceiptResult result)
    {
        Text = "Итоги расчёта";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Width = 480;
        Height = 430;

        BuildLayout(receipt, result);
    }

    public bool StartPaymentRequested { get; private set; }

    private void BuildLayout(LocalReceiptDto receipt, CalculateReceiptResult result)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            RowCount = 0,
            Padding = new Padding(18),
            AutoSize = true
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var discountAmount = Math.Max(0m, receipt.InitialAmount - receipt.FinalAmount);
        var message = string.IsNullOrWhiteSpace(result.TerminalInfo?.Message)
            || result.TerminalInfo.Message.Contains("ждём", StringComparison.OrdinalIgnoreCase)
                ? "Чек обработан ERP/лояльностью"
                : result.TerminalInfo!.Message;

        AddRow(panel, "Сумма до скидок:", receipt.InitialAmount.ToString("0.00"));
        AddRow(panel, "Скидка:", discountAmount.ToString("0.00"));
        AddRow(panel, "Бонусы списаны:", result.SpentBonuses.ToString("0.00"));
        AddRow(panel, "Бонусы начислятся:", result.EarnedBonuses.ToString("0.00"));
        AddRow(panel, "Итоговая сумма:", receipt.FinalAmount.ToString("0.00"), true);
        AddRow(panel, "Статус:", TranslateReceiptStatus(receipt.Status));
        AddRow(panel, "Сообщение:", message);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 58,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(10)
        };

        var payButton = new Button { Text = "Оплатить", Width = 130, Height = 36 };
        payButton.Click += (_, _) =>
        {
            StartPaymentRequested = true;
            DialogResult = DialogResult.OK;
            Close();
        };

        var backButton = new Button { Text = "Вернуться к чеку", Width = 150, Height = 36 };
        backButton.Click += (_, _) =>
        {
            StartPaymentRequested = false;
            DialogResult = DialogResult.Cancel;
            Close();
        };

        buttons.Controls.Add(payButton);
        buttons.Controls.Add(backButton);

        Controls.Add(panel);
        Controls.Add(buttons);
    }

    private static void AddRow(TableLayoutPanel panel, string caption, string value, bool bold = false)
    {
        var row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));

        panel.Controls.Add(new Label
        {
            Text = caption,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, row);

        panel.Controls.Add(new Label
        {
            Text = value,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = bold ? new Font(SystemFonts.DefaultFont.FontFamily, 12, FontStyle.Bold) : SystemFonts.DefaultFont
        }, 1, row);
    }

    private static string TranslateReceiptStatus(string? status)
    {
        return status switch
        {
            "ReadyForPayment" => "Готов к оплате",
            "WaitingForLoyalty" => "Ждём обработку лояльности",
            "SentToErp" => "Отправлен в ERP",
            "Failed" => "Ошибка",
            _ => status ?? "-"
        };
    }
}
