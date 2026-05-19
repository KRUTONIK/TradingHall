
namespace LoyaltyDesktop.App.Forms.Offers;

public partial class PersonalOfferEditorForm : Form
{
    private readonly int _offerId;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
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

        TextBoxInputRestrictions.ApplyRussianPhoneMask(textBoxOwnerPhone);

        comboBoxOfferKind.SelectedIndexChanged += (_, __) => UpdateOfferKindState();
        comboBoxApplicability.SelectedIndexChanged += (_, __) => UpdateApplicabilityState();
        comboBoxDiscountType.SelectedIndexChanged += (_, __) => UpdateNumericLimits();
        comboBoxBonusType.SelectedIndexChanged += (_, __) => UpdateNumericLimits();
        dateTimeStart.ValueChanged += (_, __) => UpdateDateLimits();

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
        UpdateNumericLimits();
        UpdateDateLimits();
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

    private void UpdateNumericLimits()
    {
        ConfigureNumericLimit(numericDiscount, FromDiscountTypeText(comboBoxDiscountType.Text), isDiscount: true);
        ConfigureNumericLimit(numericBonus, FromBonusTypeText(comboBoxBonusType.Text), isDiscount: false);
    }

    private static void ConfigureNumericLimit(NumericUpDown control, string type, bool isDiscount)
    {
        control.Minimum = 0;
        control.Maximum = type == "Percent"
            ? (isDiscount ? 99.99m : 100m)
            : 1000000m;
        if (control.Value > control.Maximum)
            control.Value = control.Maximum;
    }

    private void UpdateDateLimits()
    {
        if (dateTimeEnd.Value <= dateTimeStart.Value)
        {
            dateTimeEnd.Value = dateTimeStart.Value.Date.AddDays(1);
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
