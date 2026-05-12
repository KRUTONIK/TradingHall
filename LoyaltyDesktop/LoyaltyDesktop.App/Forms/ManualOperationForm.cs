using LoyaltyDesktop.Core;

namespace LoyaltyDesktop.App.Forms;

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
