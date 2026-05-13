namespace LoyaltyDesktop.App.Forms.Shell;

public partial class MainForm
{
    private async void buttonSearchCustomer_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            var customer = await _customerCardService.SearchAsync(textBoxPurchaseCustomerPhone.Text.Trim(), CancellationToken.None);
            await SetCurrentCustomerAsync(customer, updatePurchasePhone: true, updateOpsPhone: true, refreshTerminal: true);
        });
    }

    private async void buttonOpsSearchCustomer_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            var customer = await _customerCardService.SearchAsync(textBoxOpsCustomerPhone.Text.Trim(), CancellationToken.None);
            await SetCurrentCustomerAsync(customer, updatePurchasePhone: true, updateOpsPhone: true, refreshTerminal: false);
        });
    }

    private async Task SetCurrentCustomerAsync(CustomerCardModel customer, bool updatePurchasePhone, bool updateOpsPhone, bool refreshTerminal)
    {
        _currentCustomer = customer;
        _operationCoordinator.SelectCustomer(customer);
        if (updatePurchasePhone)
            textBoxPurchaseCustomerPhone.Text = customer.Phone;
        if (updateOpsPhone)
            textBoxOpsCustomerPhone.Text = customer.Phone;

        var summary = $"{customer.Name} | {customer.Phone} | бонусы: {customer.BonusBalance:0.##}";
        labelPurchaseCustomerInfo.Text = summary;
        labelOpsCustomerInfo.Text = summary;

        if (refreshTerminal)
        {
            var terminal = await _customerCardService.GetTerminalInfoAsync(customer.Phone, CancellationToken.None);
            textBoxTerminal.Text = _deviceNotificationService.ShowCustomerSummary(terminal);
        }
        else
        {
            textBoxOpsSummary.Text = _deviceNotificationService.ShowCustomerSummary(customer);
        }

        ApplyWorkflowState();
    }

    private async void buttonOpenRegistration_Click(object sender, EventArgs e)
    {
        using var form = new CustomerRegistrationForm(_customerCardService);
        if (form.ShowDialog(this) == DialogResult.OK && form.CreatedCustomer is not null)
            await SetCurrentCustomerAsync(form.CreatedCustomer, updatePurchasePhone: true, updateOpsPhone: true, refreshTerminal: false);
    }

    private async void buttonOpenRecovery_Click(object sender, EventArgs e)
    {
        using var form = new CustomerRecoveryForm(_customerCardService);
        if (form.ShowDialog(this) == DialogResult.OK && form.UpdatedCustomer is not null)
            await SetCurrentCustomerAsync(form.UpdatedCustomer, updatePurchasePhone: true, updateOpsPhone: true, refreshTerminal: false);
    }

    private async void buttonOpenManualOperations_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            if (_currentCustomer is null)
                _currentCustomer = await _customerCardService.SearchAsync(textBoxOpsCustomerPhone.Text.Trim(), CancellationToken.None);

            using var form = new ManualOperationForm(_customerCardService, _currentCustomer);
            if (form.ShowDialog(this) == DialogResult.OK && form.UpdatedCustomer is not null)
                await SetCurrentCustomerAsync(form.UpdatedCustomer, updatePurchasePhone: true, updateOpsPhone: true, refreshTerminal: false);
        });
    }

    private async void buttonOpenHistory_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            if (_currentCustomer is null)
                _currentCustomer = await _customerCardService.SearchAsync(textBoxOpsCustomerPhone.Text.Trim(), CancellationToken.None);

            var history = await _customerCardService.GetHistoryAsync(_currentCustomer.Phone, CancellationToken.None);
            var offers = await _customerCardService.GetCouponsAsync(_currentCustomer.Phone, CancellationToken.None);
            using var form = new CustomerHistoryForm(_currentCustomer, history, offers);
            form.ShowDialog(this);
        });
    }
}
