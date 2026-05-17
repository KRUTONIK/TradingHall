
namespace LoyaltyDesktop.App.Forms.Customers;

public partial class CustomerRegistrationForm : Form
{
    private readonly CustomerCardService _service;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public CustomerCardModel? CreatedCustomer { get; private set; }
    public CustomerRegistrationForm(CustomerCardService service)
    {
        _service = service;
        InitializeComponent();
        TextBoxInputRestrictions.ApplyRussianPhoneMask(textBoxPhone);
    }
    private async void buttonRegister_Click(object sender, EventArgs e)
    {
        try
        {
            CreatedCustomer = await _service.RegisterAsync(textBoxPhone.Text.Trim(), textBoxName.Text.Trim(), CancellationToken.None);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            UiErrorHelper.ShowError(this, ex);
        }
    }
}
