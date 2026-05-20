using System.Diagnostics;
using CashDeskDesktop.App.Api;
using CashDeskDesktop.App.Models;

namespace CashDeskDesktop.App.Forms;

public sealed class PaymentForm : Form
{
    private static readonly TimeSpan StripePollingTimeout = TimeSpan.FromMinutes(3);

    private readonly CashDeskApiClient _api;
    private readonly NumericUpDown _amountBox = new();
    private readonly ComboBox _paymentTypeBox = new();
    private readonly Label _certificateCodeLabel = new();
    private readonly TextBox _certificateCodeBox = new();
    private readonly DataGridView _paymentsGrid = new();
    private readonly Label _lblTotalAmountValue = new();
    private readonly Label _lblPaidAmountValue = new();
    private readonly Label _lblRemainingAmountValue = new();
    private readonly Label _changeLabel = new();
    private readonly Label _certificateInfoLabel = new();
    private readonly Label _acquiringStatusLabel = new();
    private readonly Button _addPaymentButton = new();
    private readonly Button _confirmButton = new();
    private CancellationTokenSource? _cardPaymentPollingCts;
    private bool _waitingCardPayment;

    public PaymentForm(CashDeskApiClient api, LocalReceiptDto receipt)
    {
        _api = api;
        UpdatedReceipt = receipt;

        Text = "Оплата чека";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Width = 620;
        Height = 620;

        BuildLayout();
        RefreshPaymentView();
        FormClosing += PaymentForm_FormClosing;
    }

    public LocalReceiptDto UpdatedReceipt { get; private set; }
    public ConfirmReceiptResponse? ConfirmResponse { get; private set; }
    public bool IsConfirmed { get; private set; }

    private decimal PaidAmount => UpdatedReceipt.Payments.Count > 0
        ? UpdatedReceipt.Payments.Sum(x => x.Amount)
        : UpdatedReceipt.PaidAmount;

    private decimal RemainingAmount => Math.Max(0m, UpdatedReceipt.FinalAmount - PaidAmount);

    private void BuildLayout()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(14)
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 178));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));

        var totals = BuildSummaryPanel();

        var paymentPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 3 };
        paymentPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        paymentPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        paymentPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
        paymentPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        paymentPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        paymentPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        paymentPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        paymentPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        _amountBox.DecimalPlaces = 2;
        _amountBox.Maximum = 1_000_000;
        _amountBox.Minimum = 0;
        _amountBox.Dock = DockStyle.Fill;
        _amountBox.ValueChanged += (_, _) => UpdatePaymentInputState();

        _paymentTypeBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _paymentTypeBox.Items.AddRange([
            new PaymentTypeOption("Cash", "Наличные"),
            new PaymentTypeOption("Card", "Карта"),
            new PaymentTypeOption("GiftCertificate", "Сертификат")
        ]);
        _paymentTypeBox.SelectedIndex = 0;
        _paymentTypeBox.Dock = DockStyle.Fill;
        _paymentTypeBox.SelectedIndexChanged += (_, _) => UpdatePaymentInputState();

        _certificateCodeLabel.Text = "Код сертификата";
        _certificateCodeLabel.Dock = DockStyle.Fill;
        _certificateCodeLabel.TextAlign = ContentAlignment.MiddleLeft;
        _certificateCodeBox.Dock = DockStyle.Fill;
        _certificateCodeBox.PlaceholderText = "CERT-1000";
        _certificateInfoLabel.Dock = DockStyle.Fill;
        _certificateInfoLabel.ForeColor = Color.DarkOrange;
        _certificateInfoLabel.TextAlign = ContentAlignment.MiddleLeft;

        _acquiringStatusLabel.Dock = DockStyle.Fill;
        _acquiringStatusLabel.ForeColor = Color.DarkBlue;
        _acquiringStatusLabel.TextAlign = ContentAlignment.MiddleLeft;

        _addPaymentButton.Text = "Добавить оплату";
        _addPaymentButton.Dock = DockStyle.Fill;
        _addPaymentButton.Height = 34;
        _addPaymentButton.Click += async (_, _) => await TryAsync(AddPaymentAsync);

        paymentPanel.Controls.Add(new Label { Text = "Сумма", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        paymentPanel.Controls.Add(_amountBox, 1, 0);
        paymentPanel.Controls.Add(new Label { Text = "Способ", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 2, 0);
        paymentPanel.Controls.Add(_paymentTypeBox, 3, 0);
        paymentPanel.Controls.Add(_addPaymentButton, 4, 0);
        paymentPanel.Controls.Add(_certificateCodeLabel, 0, 1);
        paymentPanel.Controls.Add(_certificateCodeBox, 1, 1);
        paymentPanel.SetColumnSpan(_certificateCodeBox, 3);
        paymentPanel.Controls.Add(_certificateInfoLabel, 4, 1);
        paymentPanel.Controls.Add(_acquiringStatusLabel, 0, 2);
        paymentPanel.SetColumnSpan(_acquiringStatusLabel, 5);

        _paymentsGrid.Dock = DockStyle.Fill;
        _paymentsGrid.ReadOnly = true;
        _paymentsGrid.AutoGenerateColumns = false;
        _paymentsGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _paymentsGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Способ",
            DataPropertyName = nameof(PaymentGridRow.PaymentType),
            Width = 170
        });
        _paymentsGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Сумма",
            DataPropertyName = nameof(PaymentGridRow.Amount),
            Width = 90
        });
        _paymentsGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Получено",
            DataPropertyName = nameof(PaymentGridRow.ReceivedAmount),
            Width = 90
        });
        _paymentsGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Сдача",
            DataPropertyName = nameof(PaymentGridRow.ChangeAmount),
            Width = 90
        });
        _paymentsGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Сгорело",
            DataPropertyName = nameof(PaymentGridRow.BurnedAmount),
            Width = 90
        });
        _paymentsGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Время",
            DataPropertyName = nameof(PaymentGridRow.PaidAt),
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill
        });

        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };

        var cancelButton = new Button { Text = "Назад", Width = 120, Height = 36 };
        cancelButton.Click += (_, _) => Close();

        _confirmButton.Text = "Подтвердить чек";
        _confirmButton.Width = 170;
        _confirmButton.Height = 36;
        _confirmButton.Click += async (_, _) => await TryAsync(ConfirmPaidAsync);

        bottom.Controls.Add(cancelButton);
        bottom.Controls.Add(_confirmButton);

        layout.Controls.Add(totals, 0, 0);
        layout.Controls.Add(paymentPanel, 0, 1);
        layout.Controls.Add(_paymentsGrid, 0, 2);
        layout.Controls.Add(bottom, 0, 3);

        Controls.Add(layout);
        UpdatePaymentInputState();
    }

    private TableLayoutPanel BuildSummaryPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 4,
            Padding = new Padding(4)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));

        _lblTotalAmountValue.Font = new Font(Font.FontFamily, 11, FontStyle.Bold);
        _lblPaidAmountValue.Font = new Font(Font.FontFamily, 11, FontStyle.Bold);
        _lblRemainingAmountValue.Font = new Font(Font.FontFamily, 14, FontStyle.Bold);
        _changeLabel.Font = new Font(Font.FontFamily, 11, FontStyle.Bold);
        _changeLabel.ForeColor = Color.DarkGreen;

        AddSummaryRow(panel, 0, "Сумма чека:", _lblTotalAmountValue);
        AddSummaryRow(panel, 1, "Уже оплачено:", _lblPaidAmountValue);
        AddSummaryRow(panel, 2, "Осталось:", _lblRemainingAmountValue);
        AddSummaryRow(panel, 3, "Сдача:", _changeLabel);

        return panel;
    }

    private static void AddSummaryRow(TableLayoutPanel panel, int row, string caption, Label valueLabel)
    {
        panel.Controls.Add(new Label
        {
            Text = caption,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, row);

        valueLabel.Dock = DockStyle.Fill;
        valueLabel.TextAlign = ContentAlignment.MiddleLeft;
        panel.Controls.Add(valueLabel, 1, row);
    }

    private async Task AddPaymentAsync()
    {
        var paymentType = GetSelectedPaymentType();
        if (_amountBox.Value <= 0)
        {
            MessageBox.Show(
                paymentType == "Cash" ? "Введите сумму, которую дал покупатель" : "Сумма оплаты должна быть больше нуля",
                "Оплата",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        if (paymentType == "Card" && _amountBox.Value > RemainingAmount)
        {
            MessageBox.Show("Картой нельзя оплатить больше остатка по чеку", "Оплата", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (paymentType == "Card")
        {
            await StartCardPaymentAsync(_amountBox.Value);
            return;
        }

        var certificateCode = paymentType == "GiftCertificate"
            ? _certificateCodeBox.Text.Trim()
            : null;

        if (paymentType == "GiftCertificate" && string.IsNullOrWhiteSpace(certificateCode))
        {
            MessageBox.Show("Введите код сертификата", "Оплата", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var response = await _api.Payment.PayAsync(
            UpdatedReceipt.LocalReceiptId,
            paymentType,
            _amountBox.Value,
            certificateCode);
        UpdatedReceipt = response.Receipt;
        _certificateCodeBox.Clear();
        RefreshPaymentView();
        MessageBox.Show(BuildPaymentMessage(response), "Оплата", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task StartCardPaymentAsync(decimal amount)
    {
        StopCardPaymentPolling();
        SetStripeWaitingState(true);
        _acquiringStatusLabel.Text = "Создаём платёж Stripe...";

        CreateCardPaymentResponse payment;
        try
        {
            payment = await _api.Payment.CreateCardPaymentAsync(UpdatedReceipt.LocalReceiptId, amount);
        }
        catch (ApiException ex)
        {
            RestorePaymentInputState();
            MessageBox.Show(
                $"Не удалось создать платёж Stripe. Вы можете выбрать другой способ оплаты.{Environment.NewLine}{Environment.NewLine}{ex.Message}",
                "Оплата картой",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        var checkoutUrl = string.IsNullOrWhiteSpace(payment.CheckoutUrl)
            ? payment.ConfirmationUrl
            : payment.CheckoutUrl;
        if (string.IsNullOrWhiteSpace(checkoutUrl))
        {
            RestorePaymentInputState();
            MessageBox.Show(
                "Не удалось создать платёж Stripe. Вы можете выбрать другой способ оплаты.",
                "Оплата картой",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        try
        {
            OpenPaymentPage(checkoutUrl);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            Console.WriteLine(ex);
            RestorePaymentInputState();
            MessageBox.Show(
                "Не удалось открыть Stripe Checkout. Вы можете выбрать другой способ оплаты.",
                "Оплата картой",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        _acquiringStatusLabel.Text = "Ожидаем оплату через Stripe...";
        MessageBox.Show("Откройте страницу оплаты в браузере", "Оплата картой", MessageBoxButtons.OK, MessageBoxIcon.Information);

        _cardPaymentPollingCts = new CancellationTokenSource();
        try
        {
            await PollCardPaymentAsync(payment.PaymentId, _cardPaymentPollingCts.Token);
        }
        catch (OperationCanceledException) when (_cardPaymentPollingCts?.IsCancellationRequested == true)
        {
            RestorePaymentInputState();
        }
        catch (ApiException ex)
        {
            RestorePaymentInputState();
            MessageBox.Show(
                $"Не удалось проверить платёж Stripe. Вы можете выбрать другой способ оплаты.{Environment.NewLine}{Environment.NewLine}{ex.Message}",
                "Оплата картой",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            Console.WriteLine(ex);
            RestorePaymentInputState();
            MessageBox.Show(
                "Не удалось завершить оплату Stripe. Вы можете выбрать другой способ оплаты.",
                "Оплата картой",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private async Task PollCardPaymentAsync(string paymentId, CancellationToken cancellationToken)
    {
        var startedAt = DateTime.UtcNow;
        while (!cancellationToken.IsCancellationRequested)
        {
            var status = await _api.Payment.GetCardPaymentStatusAsync(paymentId, cancellationToken);
            _acquiringStatusLabel.Text = status.Message;

            if (status.Receipt is not null)
            {
                UpdatedReceipt = status.Receipt;
            }

            if (status.Status == "Succeeded" && status.Paid)
            {
                StopCardPaymentPolling();
                RefreshPaymentView();
                MessageBox.Show("Оплата картой прошла успешно", "Оплата картой", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (IsTerminalStripeStatus(status.Status))
            {
                RestorePaymentInputState();
                RefreshPaymentView();
                MessageBox.Show(BuildStripeTerminalMessage(status.Status, status.Message), "Оплата картой", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (DateTime.UtcNow - startedAt > StripePollingTimeout)
            {
                RestorePaymentInputState();
                RefreshPaymentView();
                MessageBox.Show("Платёж Stripe пока не подтверждён. Можно повторить проверку позже или выбрать другой способ оплаты.", "Оплата картой", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        }
    }

    private static void OpenPaymentPage(string confirmationUrl)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = confirmationUrl,
            UseShellExecute = true
        });
    }

    private async Task ConfirmPaidAsync()
    {
        if (!string.Equals(UpdatedReceipt.Status, "Paid", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Сначала оплатите чек полностью", "Оплата", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var response = await _api.Receipt.ConfirmPaidAsync(UpdatedReceipt.LocalReceiptId);
        ConfirmResponse = response;
        UpdatedReceipt = response.Receipt;
        IsConfirmed = true;
        RefreshPaymentView();

        if (UpdatedReceipt.IsOfflineCreated
            && UpdatedReceipt.SyncStatus is "Pending" or "Processing" or "Failed")
        {
            MessageBox.Show(
                "ERP сейчас недоступна, чек сохранён локально и будет отправлен позже",
                "Подтверждение",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        else if (!string.IsNullOrWhiteSpace(response.Message))
        {
            MessageBox.Show(response.Message, "Подтверждение", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private void RefreshPaymentView()
    {
        UpdatePaymentSummary();

        _paymentsGrid.DataSource = UpdatedReceipt.Payments
            .Select(x => new PaymentGridRow(
                FormatPaymentType(x),
                x.Amount.ToString("N2"),
                x.ReceivedAmount?.ToString("N2") ?? "-",
                x.ChangeAmount?.ToString("N2") ?? "-",
                x.BurnedAmount?.ToString("N2") ?? "-",
                x.PaidAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss")))
            .ToList();
    }

    private void UpdatePaymentInputState()
    {
        var paymentType = GetSelectedPaymentType();
        var isCash = paymentType == "Cash";
        var isGiftCertificate = paymentType == "GiftCertificate";

        _certificateCodeLabel.Visible = isGiftCertificate;
        _certificateCodeBox.Visible = isGiftCertificate;
        _certificateInfoLabel.Visible = isGiftCertificate;
        _changeLabel.Visible = isCash;
        _amountBox.Enabled = !_waitingCardPayment;
        _paymentTypeBox.Enabled = !_waitingCardPayment;
        _certificateCodeBox.Enabled = !_waitingCardPayment;
        _addPaymentButton.Enabled = RemainingAmount > 0 && !_waitingCardPayment;

        if (!isGiftCertificate)
        {
            _certificateCodeBox.Clear();
            _certificateInfoLabel.Text = string.Empty;
        }
        else
        {
            _certificateInfoLabel.Text = "Сертификат будет списан после подтверждения оплаты";
        }

        if (!isCash)
        {
            UpdateChangeLabel(0m);
            return;
        }

        if (_amountBox.Value > RemainingAmount)
        {
            UpdateChangeLabel(_amountBox.Value - RemainingAmount);
            return;
        }

        if (RemainingAmount <= 0)
        {
            RefreshChangeLabelFromPayments();
            return;
        }

        UpdateChangeLabel(0m);
    }

    private void UpdateChangeLabel(decimal changeAmount)
    {
        _changeLabel.Text = $"{Math.Max(0m, changeAmount):N2} ₽";
    }

    private void RefreshChangeLabelFromPayments()
    {
        UpdateChangeLabel(GetLastCashChangeAmountForDisplay(UpdatedReceipt.Payments));
    }

    public static decimal GetLastCashChangeAmountForDisplay(IEnumerable<LocalReceiptPaymentDto> payments)
    {
        return payments
            .Where(x => string.Equals(x.PaymentType, "Cash", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.PaidAt)
            .ThenByDescending(x => x.Id)
            .Select(x => x.ChangeAmount ?? 0m)
            .FirstOrDefault();
    }

    private void UpdatePaymentSummary()
    {
        var total = UpdatedReceipt.FinalAmount;
        var paid = PaidAmount;
        var remaining = Math.Max(0m, total - paid);

        _lblTotalAmountValue.Text = total.ToString("N2");
        _lblPaidAmountValue.Text = paid.ToString("N2");
        _lblRemainingAmountValue.Text = remaining.ToString("N2");
        _lblRemainingAmountValue.ForeColor = remaining > 0 ? Color.DarkRed : Color.DarkGreen;

        _amountBox.Value = remaining > 0 ? Math.Min(remaining, _amountBox.Maximum) : 0m;
        _addPaymentButton.Enabled = remaining > 0 && !_waitingCardPayment;
        _confirmButton.Enabled = paid >= total && total > 0;
        UpdatePaymentInputState();
    }

    private void PaymentForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (string.Equals(UpdatedReceipt.Status, "Paid", StringComparison.OrdinalIgnoreCase) && !IsConfirmed)
        {
            MessageBox.Show(
                "Чек уже оплачен. Сначала подтвердите чек.",
                "Оплата",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            e.Cancel = true;
            return;
        }

        StopCardPaymentPolling();
    }

    private async Task TryAsync(Func<Task> action)
    {
        try
        {
            UseWaitCursor = true;
            await action();
        }
        catch (ApiException ex)
        {
            if (_waitingCardPayment)
            {
                RestorePaymentInputState();
            }

            MessageBox.Show(ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (OperationCanceledException) when (_cardPaymentPollingCts?.IsCancellationRequested == true)
        {
            RestorePaymentInputState();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            Console.WriteLine(ex);
            if (_waitingCardPayment)
            {
                RestorePaymentInputState();
            }

            MessageBox.Show("Не удалось выполнить оплату. Подробности выведены в Debug.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            UseWaitCursor = false;
        }
    }

    private void StopCardPaymentPolling()
    {
        var cancellationSource = _cardPaymentPollingCts;
        if (cancellationSource is null)
        {
            _waitingCardPayment = false;
            return;
        }

        _cardPaymentPollingCts = null;
        cancellationSource.Cancel();
        cancellationSource.Dispose();
        _waitingCardPayment = false;
    }

    private void SetStripeWaitingState(bool isWaiting)
    {
        _waitingCardPayment = isWaiting;
        if (!isWaiting)
        {
            _acquiringStatusLabel.Text = string.Empty;
        }

        UpdatePaymentInputState();
    }

    private void RestorePaymentInputState()
    {
        StopCardPaymentPolling();
        SetStripeWaitingState(false);
    }

    private static bool IsTerminalStripeStatus(string? status)
    {
        return status is "Failed" or "Canceled" or "Expired" or "AlreadyPaid" or "Ignored" or "Conflict";
    }

    private static string BuildStripeTerminalMessage(string? status, string? serverMessage)
    {
        return status switch
        {
            "Canceled" => "Платёж Stripe отменён. Вы можете выбрать другой способ оплаты.",
            "Expired" => "Платёж Stripe истёк. Вы можете выбрать другой способ оплаты.",
            "AlreadyPaid" or "Ignored" or "Conflict" => "Чек уже оплачен другим способом.",
            "Failed" when !string.IsNullOrWhiteSpace(serverMessage) => $"{serverMessage}{Environment.NewLine}Вы можете выбрать другой способ оплаты.",
            "Failed" => "Платёж Stripe не завершён. Вы можете выбрать другой способ оплаты.",
            _ when !string.IsNullOrWhiteSpace(serverMessage) => serverMessage,
            _ => "Платёж Stripe не завершён. Вы можете выбрать другой способ оплаты."
        };
    }

    private static string TranslatePaymentType(string? paymentType)
    {
        return paymentType switch
        {
            "Cash" => "Наличные",
            "Card" => "Карта",
            "GiftCertificate" => "Сертификат",
            "Mixed" => "Смешанная оплата",
            _ => paymentType ?? "-"
        };
    }

    private static string FormatPaymentType(LocalReceiptPaymentDto payment)
    {
        if (string.Equals(payment.PaymentType, "GiftCertificate", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(payment.CertificateCode))
        {
            return $"Сертификат {payment.CertificateCode}";
        }

        return TranslatePaymentType(payment.PaymentType);
    }

    private string GetSelectedPaymentType()
    {
        return _paymentTypeBox.SelectedItem is PaymentTypeOption option
            ? option.Code
            : "Cash";
    }

    private static string BuildPaymentMessage(PayReceiptResponse response)
    {
        var lines = new List<string> { response.Message };

        if (response.ChangeAmount > 0)
        {
            lines.Add($"Сдача: {response.ChangeAmount:N2} ₽");
        }

        if (response.BurnedAmount > 0)
        {
            lines.Add($"Будет зачтено: {response.CreditedAmount:N2} ₽. Остаток сертификата {response.BurnedAmount:N2} ₽ сгорит.");
        }
        else if (response.Receipt.Payments.LastOrDefault()?.PaymentType == "GiftCertificate")
        {
            lines.Add("Сертификат будет списан после подтверждения оплаты");
        }

        return string.Join(Environment.NewLine, lines);
    }

    private sealed record PaymentTypeOption(string Code, string Text)
    {
        public override string ToString()
        {
            return Text;
        }
    }

    private sealed record PaymentGridRow(
        string PaymentType,
        string Amount,
        string ReceivedAmount,
        string ChangeAmount,
        string BurnedAmount,
        string PaidAt);
}

