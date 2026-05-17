
namespace LoyaltyDesktop.App.Forms.Customers;

public partial class ManualOperationForm : Form
{
    private readonly CustomerCardService _customerCardService;

    public ManualOperationForm(CustomerCardService customerCardService, CustomerCardModel? currentCustomer = null)
    {
        _customerCardService = customerCardService;
        InitializeComponent();
        TextBoxInputRestrictions.ApplyRussianPhoneMask(textBoxPhone);
        if (currentCustomer is not null)
        {
            textBoxPhone.Text = currentCustomer.Phone;
            labelCurrentCustomer.Text = $"{currentCustomer.Name} — текущий баланс {currentCustomer.BonusBalance:0.##}";
        }
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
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
