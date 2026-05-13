namespace LoyaltyDesktop.App.Forms.Shell;

public partial class MainForm
{
    private async void MainForm_Shown(object? sender, EventArgs e)
    {
        if (_bootstrapStarted)
            return;

        _bootstrapStarted = true;
        await RunWithHandlingAsync(async () =>
        {
            RebuildTabs();
            await EnsureWorkstationAndQueueAsync();
            await _purchaseInboxFeed.StartAsync(CancellationToken.None);
            if (_roleAccessService.CanOpenSettingsTab(_sessionContext.Role))
            {
                await LoadReferenceDataAsync();
                await ReloadOfferCatalogAsync();
            }
            RebuildTabs();
            ApplyWorkflowState();
        });
    }

    private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        _closing = true;
        _receiptStatusTimer.Stop();
        try { _receiptWatchCts?.Cancel(); } catch { }
        _purchaseInboxFeed.PurchaseReceived -= PurchaseInboxFeed_PurchaseReceived;
        _purchaseInboxFeed.StatusChanged -= PurchaseInboxFeed_StatusChanged;
        try { _ = _purchaseInboxFeed.StopAsync(CancellationToken.None); } catch { }
    }

    private void MainForm_FormClosed(object? sender, FormClosedEventArgs e)
    {
        try { _purchaseInboxFeed.Dispose(); } catch { }
    }

    private Task InvokeAsync(Func<Task> action)
    {
        var tcs = new TaskCompletionSource();
        BeginInvoke(new MethodInvoker(async () =>
        {
            try
            {
                await action();
                tcs.SetResult();
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        }));
        return tcs.Task;
    }

    private async void buttonSwitchUser_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            RequestSwitchUser = true;
            await _authenticationService.LogoutAsync(CancellationToken.None);
            Close();
        });
    }

    private async Task RunWithHandlingAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            UiErrorHelper.ShowError(this, ex);
        }
    }
}
