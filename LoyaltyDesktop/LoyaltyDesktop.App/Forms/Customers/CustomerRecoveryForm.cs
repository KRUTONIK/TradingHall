
namespace LoyaltyDesktop.App.Forms.Customers;

public partial class CustomerRecoveryForm : Form
{
    private readonly CustomerCardService _service;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public CustomerCardModel? UpdatedCustomer { get; private set; }
    public CustomerRecoveryForm(CustomerCardService service)
    {
        _service = service;
        InitializeComponent();
        TextBoxInputRestrictions.ApplyRussianPhoneMask(textBoxOldPhone);
        TextBoxInputRestrictions.ApplyRussianPhoneMask(textBoxNewPhone);
        TextBoxInputRestrictions.ApplySixDigitCodeMask(textBoxCode);
    }
    private async void buttonRequestCode_Click(object sender, EventArgs e)
    {
        try
        {
            var msg = await _service.RequestRecoveryAsync(textBoxOldPhone.Text.Trim(), textBoxName.Text.Trim(), textBoxNewPhone.Text.Trim(), CancellationToken.None);
            labelStatus.Text = $"Код отправлен на {msg.Target}";
        }
        catch (Exception ex)
        {
            UiErrorHelper.ShowError(this, ex);
        }
    }

    private async void buttonConfirm_Click(object sender, EventArgs e)
    {
        try
        {
            UpdatedCustomer = await _service.ConfirmRecoveryAsync(textBoxOldPhone.Text.Trim(), textBoxName.Text.Trim(), textBoxNewPhone.Text.Trim(), textBoxCode.Text.Trim(), CancellationToken.None);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            UiErrorHelper.ShowError(this, ex);
        }
    }
}
