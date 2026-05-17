namespace LoyaltyDesktop.App.Forms.Customers;

public partial class CustomerHistoryForm : Form
{
    private readonly CustomerCardModel _customer;
    private readonly CustomerCardService _service;
    private readonly InputValidator _validator = new();

    public CustomerHistoryForm(CustomerCardModel customer, CustomerCardService service)
    {
        _customer = customer;
        _service = service;
        InitializeComponent();
        labelCustomer.Text = $"{customer.Name} ({customer.Phone}) — бонусов: {customer.BonusBalance:0.##}";
        dateTimeHistoryFrom.Value = DateTime.Today.AddMonths(-1);
        dateTimeHistoryTo.Value = DateTime.Today;
        ConfigureHistoryGrid();
        ConfigureOffersGrid();
        Shown += CustomerHistoryForm_Shown;
    }

    private async void CustomerHistoryForm_Shown(object? sender, EventArgs e)
    {
        await LoadHistoryAsync();
    }

    private async void buttonRefreshHistory_Click(object sender, EventArgs e)
    {
        await LoadHistoryAsync();
    }

    private async Task LoadHistoryAsync()
    {
        try
        {
            buttonRefreshHistory.Enabled = false;
            textBoxStatus.Text = "Загрузка истории...";
            var fromUtc = dateTimeHistoryFrom.Value.Date.ToUniversalTime();
            var toExclusiveUtc = dateTimeHistoryTo.Value.Date.AddDays(1).ToUniversalTime();
            _validator.ValidateHistoryPeriod(fromUtc, toExclusiveUtc);

            var history = await _service.GetHistoryAsync(_customer.Phone, fromUtc, toExclusiveUtc, CancellationToken.None);
            var offers = await _service.GetCouponsAsync(_customer.Phone, CancellationToken.None);
            var historyRows = history.ToList();
            dataGridViewHistory.DataSource = historyRows;
            dataGridViewOffers.DataSource = offers.ToList();
            textBoxStatus.Text = $"Найдено операций: {historyRows.Count}. Период: {dateTimeHistoryFrom.Value:dd.MM.yyyy} — {dateTimeHistoryTo.Value:dd.MM.yyyy}.";
        }
        catch (Exception ex)
        {
            UiErrorHelper.ShowError(this, ex);
            textBoxStatus.Text = "История не загружена. Исправьте параметры периода и повторите запрос.";
        }
        finally
        {
            buttonRefreshHistory.Enabled = true;
        }
    }

    private void ConfigureHistoryGrid()
    {
        dataGridViewHistory.AutoGenerateColumns = false;
        dataGridViewHistory.Columns.Clear();
        AddColumn(dataGridViewHistory, "CreatedAt", "Дата", "dd.MM.yyyy HH:mm");
        AddColumn(dataGridViewHistory, "OperationDisplay", "Операция");
        AddColumn(dataGridViewHistory, "Amount", "Сумма", "0.##");
        AddColumn(dataGridViewHistory, "BalanceBefore", "Было", "0.##");
        AddColumn(dataGridViewHistory, "BalanceAfter", "Стало", "0.##");
        AddColumn(dataGridViewHistory, "SourceDisplay", "Источник");
        AddColumn(dataGridViewHistory, "Description", "Описание");
        AddColumn(dataGridViewHistory, "WorkerDisplay", "Работник");
    }

    private void ConfigureOffersGrid()
    {
        dataGridViewOffers.AutoGenerateColumns = false;
        dataGridViewOffers.Columns.Clear();
        AddColumn(dataGridViewOffers, "OfferTypeDisplay", "Тип");
        AddColumn(dataGridViewOffers, "Name", "Название");
        AddColumn(dataGridViewOffers, "Code", "Промокод");
        AddColumn(dataGridViewOffers, "OwnerCustomerPhone", "Телефон");
        AddColumn(dataGridViewOffers, "DiscountDisplay", "Скидка");
        AddColumn(dataGridViewOffers, "BonusDisplay", "Бонусы");
        AddColumn(dataGridViewOffers, "ApplicabilityDisplay", "Применимость");
        AddColumn(dataGridViewOffers, "EndDate", "Действует до", "dd.MM.yyyy");
    }

    private static void AddColumn(DataGridView grid, string property, string caption, string? format = null)
    {
        var column = new DataGridViewTextBoxColumn
        {
            DataPropertyName = property,
            HeaderText = caption,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        };
        if (!string.IsNullOrWhiteSpace(format))
            column.DefaultCellStyle.Format = format;
        grid.Columns.Add(column);
    }
}
