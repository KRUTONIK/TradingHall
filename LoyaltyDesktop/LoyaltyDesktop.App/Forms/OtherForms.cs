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

public partial class PersonalOfferEditorForm : Form
{
    private readonly int _offerId;
    public PersonalOfferModel? Offer { get; private set; }

    public PersonalOfferEditorForm(IReadOnlyCollection<ProductReferenceModel> products, IReadOnlyCollection<CategoryReferenceModel> categories, PersonalOfferModel? current = null)
    {
        InitializeComponent();
        _offerId = current?.Id ?? 0;

        comboBoxOfferKind.Items.AddRange(["Акция", "Купон"]);
        comboBoxStatus.Items.AddRange(["Активно", "Архив"]);
        comboBoxDiscountType.Items.AddRange(["Процентная", "Фиксированная"]);
        comboBoxBonusType.Items.AddRange(["Фиксированное начисление", "Процент от суммы"]);
        comboBoxApplicability.Items.AddRange(["Весь чек", "Товар", "Категория"]);

        comboBoxProducts.DataSource = products.ToList();
        comboBoxProducts.DisplayMember = "Name";
        comboBoxProducts.ValueMember = "Id";
        comboBoxCategories.DataSource = categories.ToList();
        comboBoxCategories.DisplayMember = "Name";
        comboBoxCategories.ValueMember = "Id";

        comboBoxOfferKind.SelectedIndexChanged += (_, __) => UpdateOfferKindState();
        comboBoxApplicability.SelectedIndexChanged += (_, __) => UpdateApplicabilityState();

        comboBoxOfferKind.SelectedIndex = 0;
        comboBoxStatus.SelectedIndex = 0;
        comboBoxDiscountType.SelectedIndex = 0;
        comboBoxBonusType.SelectedIndex = 0;
        comboBoxApplicability.SelectedIndex = 0;
        dateTimeStart.Value = DateTime.Today;
        dateTimeEnd.Value = DateTime.Today.AddDays(14);

        if (current is not null)
        {
            comboBoxOfferKind.Text = string.IsNullOrWhiteSpace(current.Code) ? "Акция" : "Купон";
            textBoxOwnerPhone.Text = current.OwnerCustomerPhone ?? string.Empty;
            textBoxCode.Text = current.Code ?? string.Empty;
            textBoxName.Text = current.Name;
            textBoxDescription.Text = current.Description ?? string.Empty;
            comboBoxStatus.Text = ToStatusText(current.StatusType);
            comboBoxDiscountType.Text = ToDiscountTypeText(current.DiscountType);
            comboBoxBonusType.Text = ToBonusTypeText(current.BonusAccrualType);
            comboBoxApplicability.Text = ToApplicabilityText(current.Applicability);
            numericDiscount.Value = Clamp(current.DiscountValue, numericDiscount.Minimum, numericDiscount.Maximum);
            numericBonus.Value = Clamp(current.BonusValue, numericBonus.Minimum, numericBonus.Maximum);
            numericMinReceipt.Value = Clamp(current.MinReceiptAmount, numericMinReceipt.Minimum, numericMinReceipt.Maximum);
            dateTimeStart.Value = current.StartDate.ToLocalTime();
            dateTimeEnd.Value = current.EndDate.ToLocalTime();
            if (current.TargetProductId.HasValue) comboBoxProducts.SelectedValue = current.TargetProductId.Value;
            if (current.TargetCategoryId.HasValue) comboBoxCategories.SelectedValue = current.TargetCategoryId.Value;
        }

        UpdateOfferKindState();
        UpdateApplicabilityState();
    }

    private void buttonSave_Click(object sender, EventArgs e)
    {
        try
        {
            var isCoupon = comboBoxOfferKind.Text == "Купон";
            var applicability = FromApplicabilityText(comboBoxApplicability.Text);

            int? productId = null;
            int? categoryId = null;
            if (applicability == "Product" && comboBoxProducts.SelectedValue is int selectedProductId)
                productId = selectedProductId;
            if (applicability == "Category" && comboBoxCategories.SelectedValue is int selectedCategoryId)
                categoryId = selectedCategoryId;

            Offer = new PersonalOfferModel(
                _offerId,
                FromStatusText(comboBoxStatus.Text),
                isCoupon && !string.IsNullOrWhiteSpace(textBoxCode.Text) ? textBoxCode.Text.Trim().ToUpperInvariant() : null,
                null,
                textBoxName.Text.Trim(),
                string.IsNullOrWhiteSpace(textBoxDescription.Text) ? null : textBoxDescription.Text.Trim(),
                dateTimeStart.Value.ToUniversalTime(),
                dateTimeEnd.Value.ToUniversalTime(),
                FromDiscountTypeText(comboBoxDiscountType.Text),
                numericDiscount.Value,
                FromBonusTypeText(comboBoxBonusType.Text),
                numericBonus.Value,
                applicability,
                productId,
                categoryId,
                numericMinReceipt.Value)
            {
                OwnerCustomerPhone = isCoupon && !string.IsNullOrWhiteSpace(textBoxOwnerPhone.Text)
                    ? textBoxOwnerPhone.Text.Trim()
                    : null
            };

            new InputValidator().ValidateOffer(Offer);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            UiErrorHelper.ShowError(this, ex);
        }
    }

    private void UpdateOfferKindState()
    {
        var isCoupon = comboBoxOfferKind.Text == "Купон";
        textBoxOwnerPhone.Enabled = isCoupon;
        textBoxCode.Enabled = isCoupon;
        if (!isCoupon)
        {
            textBoxOwnerPhone.Clear();
            textBoxCode.Clear();
        }
    }

    private void UpdateApplicabilityState()
    {
        var applicability = FromApplicabilityText(comboBoxApplicability.Text);
        var isProduct = applicability == "Product";
        var isCategory = applicability == "Category";

        comboBoxProducts.Enabled = isProduct;
        comboBoxCategories.Enabled = isCategory;

        if (!isProduct)
        {
            comboBoxProducts.SelectedIndex = -1;
        }

        if (!isCategory)
        {
            comboBoxCategories.SelectedIndex = -1;
        }
    }

    private static decimal Clamp(decimal value, decimal min, decimal max) => Math.Min(Math.Max(value, min), max);

    private static string FromStatusText(string text) => text switch
    {
        "Архив" => "Archived",
        _ => "Active"
    };

    private static string ToStatusText(string value) => value switch
    {
        "Archived" => "Архив",
        _ => "Активно"
    };

    private static string FromDiscountTypeText(string text) => text == "Фиксированная" ? "Fixed" : "Percent";
    private static string ToDiscountTypeText(string value) => value == "Fixed" ? "Фиксированная" : "Процентная";

    private static string FromBonusTypeText(string text) => text == "Процент от суммы" ? "Percent" : "Fixed";
    private static string ToBonusTypeText(string value) => value == "Percent" ? "Процент от суммы" : "Фиксированное начисление";

    private static string FromApplicabilityText(string text) => text switch
    {
        "Товар" => "Product",
        "Категория" => "Category",
        _ => "AllReceipt"
    };

    private static string ToApplicabilityText(string value) => value switch
    {
        "Product" => "Товар",
        "Category" => "Категория",
        _ => "Весь чек"
    };
}

public partial class CouponPreviewForm : Form
{
    public CouponPreviewForm(CouponModel coupon, string? preview)
        : this(new[] { coupon }, preview)
    {
    }

    public CouponPreviewForm(IReadOnlyCollection<CouponModel> coupons, string? preview)
    {
        InitializeComponent();
        var orderedCoupons = coupons.OrderBy(x => x.ExpiresAt).ThenBy(x => x.CouponCode).ToList();
        labelCode.Text = string.Join(", ", orderedCoupons.Select(x => x.CouponCode));
        labelDescription.Text = orderedCoupons.Count == 1
            ? orderedCoupons[0].Description
            : $"Купонов к печати: {orderedCoupons.Count}";
        labelExpires.Text = orderedCoupons.Count == 0
            ? "—"
            : orderedCoupons.Min(x => x.ExpiresAt).ToString("dd.MM.yyyy");
        textBoxPreview.Text = preview ?? string.Empty;
    }
}

public partial class ManualOperationForm : Form
{
    private readonly CustomerCardService _customerCardService;

    public ManualOperationForm(CustomerCardService customerCardService, CustomerCardModel? currentCustomer = null)
    {
        _customerCardService = customerCardService;
        InitializeComponent();
        if (currentCustomer is not null)
        {
            textBoxPhone.Text = currentCustomer.Phone;
            labelCurrentCustomer.Text = $"{currentCustomer.Name} — текущий баланс {currentCustomer.BonusBalance:0.##}";
        }
    }

    public CustomerCardModel? UpdatedCustomer { get; private set; }

    private async void buttonApply_Click(object sender, EventArgs e)
    {
        try
        {
            UpdatedCustomer = await _customerCardService.AdjustBalanceAsync(textBoxPhone.Text.Trim(), numericDelta.Value, textBoxReason.Text.Trim(), CancellationToken.None);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            UiErrorHelper.ShowError(this, ex);
        }
    }
}

public partial class OperationResultForm : Form
{
    public OperationResultForm() => InitializeComponent();
    public void ShowSuccess(string message) { labelResult.Text = message; labelResult.ForeColor = Color.DarkGreen; ShowDialog(); }
    public void ShowError(string message) { labelResult.Text = message; labelResult.ForeColor = Color.DarkRed; ShowDialog(); }
}
