namespace LoyaltyDesktop.App.Forms.Shell;

public partial class MainForm
{
    private static void ConfigureOffersGrid(DataGridView grid)
    {
        grid.AutoGenerateColumns = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.Columns.Clear();
        AddGridColumn(grid, "OfferTypeDisplay", "Тип");
        AddGridColumn(grid, "StatusDisplay", "Статус");
        AddGridColumn(grid, "Name", "Название");
        AddGridColumn(grid, "Code", "Промокод");
        AddGridColumn(grid, "OwnerCustomerPhone", "Телефон");
        AddGridColumn(grid, "DiscountDisplay", "Скидка");
        AddGridColumn(grid, "BonusDisplay", "Бонусы");
        AddGridColumn(grid, "ApplicabilityDisplay", "Применимость");
        AddGridColumn(grid, "MinReceiptAmount", "Мин. чек", "0.##");
        AddGridColumn(grid, "StartDate", "Начало", "dd.MM.yyyy");
        AddGridColumn(grid, "EndDate", "Окончание", "dd.MM.yyyy");
    }

    private async Task LoadReferenceDataAsync()
    {
        _products = await _loyaltySettingsService.GetProductsAsync(CancellationToken.None);
        _categories = await _loyaltySettingsService.GetCategoriesAsync(CancellationToken.None);
    }

    private async Task ReloadOfferCatalogAsync()
    {
        var catalog = await _loyaltySettingsService.GetCatalogAsync(CancellationToken.None);
        var now = DateTime.UtcNow;
        bool IsActive(PersonalOfferModel x) => string.Equals(x.StatusType, "Active", StringComparison.OrdinalIgnoreCase)
            && x.StartDate <= now
            && x.EndDate >= now;
        var active = catalog.Where(IsActive).OrderBy(x => x.EndDate).ToList();
        var inactive = catalog.Where(x => !IsActive(x)).OrderByDescending(x => x.EndDate).ToList();
        dataGridViewActiveOffers.DataSource = active;
        dataGridViewInactiveOffers.DataSource = inactive;
        dataGridViewActiveOffers.ClearSelection();
        dataGridViewInactiveOffers.ClearSelection();
        textBoxOffersStatus.Text = $"Активных: {active.Count}. Архивных: {inactive.Count}.";
    }

    private PersonalOfferModel? GetSelectedOffer()
    {
        if (dataGridViewActiveOffers.CurrentRow?.DataBoundItem is PersonalOfferModel active
            && dataGridViewActiveOffers.SelectedRows.Count > 0)
            return active;

        if (dataGridViewInactiveOffers.CurrentRow?.DataBoundItem is PersonalOfferModel inactive
            && dataGridViewInactiveOffers.SelectedRows.Count > 0)
            return inactive;

        return dataGridViewActiveOffers.CurrentRow?.DataBoundItem as PersonalOfferModel
               ?? dataGridViewInactiveOffers.CurrentRow?.DataBoundItem as PersonalOfferModel;
    }

    private async void buttonRefreshOfferCatalog_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            if (_products.Count == 0 || _categories.Count == 0)
                await LoadReferenceDataAsync();
            await ReloadOfferCatalogAsync();
        });
    }

    private async void buttonOpenOfferEditor_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            if (_products.Count == 0 || _categories.Count == 0)
                await LoadReferenceDataAsync();

            await ShowOfferEditorUntilSavedAsync(null);
        });
    }

    private async void buttonEditSelectedOffer_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            var current = GetSelectedOffer() ?? throw new InvalidOperationException("Выберите акцию или купон для редактирования.");
            if (_products.Count == 0 || _categories.Count == 0)
                await LoadReferenceDataAsync();

            await ShowOfferEditorUntilSavedAsync(current);
        });
    }


    private async Task ShowOfferEditorUntilSavedAsync(PersonalOfferModel? initialOffer)
    {
        var draft = initialOffer;
        while (true)
        {
            using var form = new PersonalOfferEditorForm(_products, _categories, draft);
            if (form.ShowDialog(this) != DialogResult.OK || form.Offer is null)
            {
                return;
            }

            PersonalOfferModel saved;
            try
            {
                saved = await _loyaltySettingsService.SaveOfferAsync(form.Offer, CancellationToken.None);
            }
            catch (Exception ex)
            {
                UiErrorHelper.ShowError(this, ex);
                draft = form.Offer;
                continue;
            }

            textBoxOffersStatus.Text = form.Offer.Id == 0
                ? $"Сохранено: {saved.Name}"
                : $"Обновлено: {saved.Name}";
            await ReloadOfferCatalogAsync();
            return;
        }
    }

    private async void buttonDeleteSelectedOffer_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            var offer = GetSelectedOffer() ?? throw new InvalidOperationException("Выберите акцию или купон для архивации.");
            await _loyaltySettingsService.DeleteOfferAsync(offer.Id, CancellationToken.None);
            textBoxOffersStatus.Text = $"«{offer.Name}» переведено в архив.";
            await ReloadOfferCatalogAsync();
        });
    }
}
