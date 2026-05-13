using LoyaltyDesktop.Core;

namespace LoyaltyDesktop.App.Forms;

public partial class CustomerHistoryForm : Form
{
    public CustomerHistoryForm(CustomerCardModel customer, IReadOnlyCollection<CustomerHistoryItemModel> history, IReadOnlyCollection<PersonalOfferModel> offers)
    {
        InitializeComponent();
        labelCustomer.Text = $"{customer.Name} ({customer.Phone}) — бонусов: {customer.BonusBalance:0.##}";
        ConfigureHistoryGrid();
        ConfigureOffersGrid();
        dataGridViewHistory.DataSource = history.ToList();
        dataGridViewOffers.DataSource = offers.ToList();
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
