using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Forms;

public sealed class ReceiptDetailsForm : Form
{
    public ReceiptDetailsForm(LocalReceiptDto receipt)
    {
        Text = "Детали чека";
        StartPosition = FormStartPosition.CenterParent;
        Width = 800;
        Height = 520;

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

        Controls.Add(itemsGrid);
        Controls.Add(info);
    }
}
