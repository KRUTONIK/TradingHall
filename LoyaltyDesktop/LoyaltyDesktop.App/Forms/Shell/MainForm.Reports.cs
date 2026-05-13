namespace LoyaltyDesktop.App.Forms.Shell;

public partial class MainForm
{
    private void ConfigureReportsGrid()
    {
        dataGridViewReports.AutoGenerateColumns = false;
        dataGridViewReports.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        dataGridViewReports.MultiSelect = false;
        dataGridViewReports.Columns.Clear();
        AddGridColumn(dataGridViewReports, "Name", "Покупатель");
        AddGridColumn(dataGridViewReports, "Phone", "Телефон");
        AddGridColumn(dataGridViewReports, "BonusBalance", "Баланс", "0.##");
        AddGridColumn(dataGridViewReports, "PurchasesCount", "Покупок");
        AddGridColumn(dataGridViewReports, "EarnedBonuses", "Начислено", "0.##");
        AddGridColumn(dataGridViewReports, "SpentBonuses", "Списано", "0.##");
    }

    private async void buttonRefreshReport_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            var from = dateTimeReportFrom.Value.Date.ToUniversalTime();
            var toExclusive = dateTimeReportTo.Value.Date.AddDays(1).ToUniversalTime();
            if (toExclusive <= from)
                throw new DesktopApiException("validation_failed", "Дата окончания периода не может быть раньше даты начала.");

            var report = await _reportsService.GetBuyerActivityAsync(from, toExclusive, CancellationToken.None);
            var rows = report.ToList();
            dataGridViewReports.DataSource = rows;
            textBoxReportsStatus.Text = $"Сформировано строк: {rows.Count}. Период: {dateTimeReportFrom.Value:dd.MM.yyyy} — {dateTimeReportTo.Value:dd.MM.yyyy}.";
        });
    }

    private async void buttonExportReport_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            var from = dateTimeReportFrom.Value.Date.ToUniversalTime();
            var toExclusive = dateTimeReportTo.Value.Date.AddDays(1).ToUniversalTime();
            if (toExclusive <= from)
                throw new DesktopApiException("validation_failed", "Дата окончания периода не может быть раньше даты начала.");

            using var save = new SaveFileDialog { Filter = "CSV|*.csv", FileName = "buyer-activity.csv" };
            if (save.ShowDialog(this) == DialogResult.OK)
            {
                var csv = await _reportsService.ExportCsvAsync(from, toExclusive, CancellationToken.None);
                await File.WriteAllTextAsync(save.FileName, csv, CancellationToken.None);
                MessageBox.Show(this, "Отчёт сохранён. CSV сформирован сервером.", "Экспорт", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        });
    }
}
