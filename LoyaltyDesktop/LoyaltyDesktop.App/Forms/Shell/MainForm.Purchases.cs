using System.Text.Json;

namespace LoyaltyDesktop.App.Forms.Shell;

public partial class MainForm
{
    private async Task EnsureWorkstationAndQueueAsync()
    {
        var ensured = await _purchaseWorkflowService.EnsureWorkstationAsync(textBoxWorkstation.Text.Trim(), CancellationToken.None);
        _operationCoordinator.SetWorkstationReady(ensured.IsReady);
        labelWorkstationStatus.Text = ensured.IsReady
            ? $"Рабочее место готово: {ensured.QueueName}"
            : $"Рабочее место ожидает модуль лояльности: {ensured.QueueName}";
        ApplyWorkflowState();
    }

    private void PurchaseInboxFeed_StatusChanged(object? sender, InboxStatusChangedEventArgs e)
    {
        if (_closing || IsDisposed)
            return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => PurchaseInboxFeed_StatusChanged(sender, e)));
            return;
        }

        labelQueueStatus.Text = e.Status;
        if (e.Connected)
            textBoxOperationResult.Text = "Подключение к очереди выполнено. Ожидается покупка из ERP/кассы.";
    }

    private void PurchaseInboxFeed_PurchaseReceived(object? sender, PendingPurchaseReceivedEventArgs e)
    {
        if (_closing || IsDisposed)
            return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => PurchaseInboxFeed_PurchaseReceived(sender, e)));
            return;
        }

        _operationCoordinator.AttachPurchase(e.Purchase);
        _lastCalculation = null;
        _operationCoordinator.ClearCustomer();
        _currentCustomer = null;
        textBoxPurchaseCustomerPhone.Clear();
        labelPurchaseCustomerInfo.Text = "Клиент для текущей покупки не выбран";
        _deviceNotificationService.ClearTerminal();
        textBoxTerminal.Clear();
        textBoxDeviceCode.Text = e.Purchase.WorkstationCode;
        textBoxWorkstation.Text = e.Purchase.WorkstationCode;
        labelIncomingPurchase.Text = $"Из очереди получена покупка: чек {e.Purchase.ReceiptId}, сумма {e.Purchase.InitialAmount:0.##}, позиций: {e.Purchase.Items.Count}";
        labelCurrentReceipt.Text = $"Ожидает обработки чек ERP: {e.Purchase.ReceiptId}";
        dataGridViewReceiptItems.DataSource = e.Purchase.Items.Select(x => new ReceiptItemRow
        {
            ProductId = x.ProductId,
            Quantity = x.Quantity,
            Price = x.Price,
            CategoryId = x.CategoryId
        }).ToList();
        textBoxOperationResult.Text = "Покупка получена из очереди ERP. Выберите клиента, задайте бонусы и купон и нажмите «Рассчитать». После этого решение об оплате принимается на тестовой кассе.";
        UpdateRequestedBonusesLimit();
        ApplyWorkflowState();
    }

    private void ApplyWorkflowState()
    {
        buttonSearchCustomer.Enabled = _operationCoordinator.CanSearchCustomer;
        buttonCalculate.Enabled = _operationCoordinator.CanCalculate;
        buttonConfirm.Enabled = false;
        buttonRollback.Enabled = false;

        buttonOpsSearchCustomer.Enabled = _roleAccessService.CanOpenCustomerOperationsTab(_sessionContext.Role);
        buttonOpenRegistration.Enabled = _roleAccessService.CanOpenCustomerOperationsTab(_sessionContext.Role);
        buttonOpenRecovery.Enabled = _roleAccessService.CanOpenCustomerOperationsTab(_sessionContext.Role);
        buttonOpenManualOperations.Enabled = _currentCustomer is not null && _roleAccessService.CanExecuteManualOperations(_sessionContext.Role);
        buttonOpenHistory.Enabled = _currentCustomer is not null;
    }

    private async void buttonEnsureWorkstation_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(EnsureWorkstationAndQueueAsync);
    }

    private async void buttonCalculate_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            if (!_operationCoordinator.CanCalculate || _operationCoordinator.CurrentPurchase is null)
                throw new InvalidOperationException("Операции по покупке разблокируются только после получения покупки из очереди и выбора клиента.");

            var incoming = _operationCoordinator.CurrentPurchase;
            var items = BuildItemsFromGrid();
            var request = new CalculatePurchaseRequestModel(
                incoming.WorkstationCode,
                string.IsNullOrWhiteSpace(textBoxPurchaseCustomerPhone.Text) ? null : textBoxPurchaseCustomerPhone.Text.Trim(),
                incoming.InitialAmount,
                string.IsNullOrWhiteSpace(textBoxCouponCode.Text) ? null : textBoxCouponCode.Text.Trim(),
                numericRequestedBonuses.Value,
                incoming.WorkstationCode,
                items);

            _lastCalculation = await _purchaseWorkflowService.CalculateAsync(request, CancellationToken.None);
            await _calculationPublisher.PublishAsync(incoming, _lastCalculation, CancellationToken.None);
            _receiptStatusTimer.Stop();
            StartReceiptWatcher(_lastCalculation.ReceiptId);
            labelCurrentReceipt.Text = $"Текущий чек ERP: {_lastCalculation.ReceiptId} | статус: {_lastCalculation.Status}";
            var calculationMessage =
                $"Предварительный расчёт выполнен и отправлен на кассу.\r\n" +
                $"Итог: {_lastCalculation.FinalAmount:0.##}\r\n" +
                $"Скидка: {_lastCalculation.DiscountAmount:0.##}\r\n" +
                $"Списано бонусов: {_lastCalculation.SpentBonuses:0.##}\r\n" +
                $"Начислено бонусов: {_lastCalculation.EarnedBonuses:0.##}\r\n" +
                $"Применённые предложения: {string.Join(", ", _lastCalculation.AppliedOfferIds)}\r\n";
            if (_lastCalculation.Warnings is { Count: > 0 })
            {
                calculationMessage += $"Предупреждения:\r\n- {string.Join("\r\n- ", _lastCalculation.Warnings)}\r\n";
            }

            textBoxOperationResult.Text = calculationMessage + "Ожидается решение кассы: оплата прошла или не прошла.";

            if (_lastCalculation.TerminalInfo is not null)
                textBoxTerminal.Text = _deviceNotificationService.ShowPurchasePreview(_lastCalculation.TerminalInfo, _lastCalculation.FinalAmount, _lastCalculation.DiscountAmount);

            ApplyWorkflowState();
        });
    }

    private async void buttonConfirm_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            if (_lastCalculation is null)
                throw new InvalidOperationException("Сначала выполните расчёт чека.");

            var result = await _purchaseWorkflowService.ConfirmAsync(_lastCalculation.ReceiptId, textBoxWorkstation.Text.Trim(), CancellationToken.None);
            labelCurrentReceipt.Text = $"Текущий чек: {result.ReceiptId} | статус: {result.Status}";
            textBoxOperationResult.Text = result.Message;
            textBoxTerminal.Text = _deviceNotificationService.ShowSuccessMessage("Покупка оплачена и подтверждена.");

            ShowCouponsSentToPrintMessage(result.CouponsToPrint.Count);

            if (!string.IsNullOrWhiteSpace(textBoxPurchaseCustomerPhone.Text))
            {
                var customer = await _customerCardService.SearchAsync(textBoxPurchaseCustomerPhone.Text.Trim(), CancellationToken.None);
                await SetCurrentCustomerAsync(customer, updatePurchasePhone: true, updateOpsPhone: true, refreshTerminal: false);
            }

            ClearPurchaseAfterWorkflow("Покупка проведена. Ожидается следующий чек из очереди ERP.");
        });
    }

    private async void buttonRollback_Click(object sender, EventArgs e)
    {
        await RunWithHandlingAsync(async () =>
        {
            if (_lastCalculation is null)
                throw new InvalidOperationException("Сначала выполните расчёт чека.");

            var result = await _purchaseWorkflowService.RollbackAsync(_lastCalculation.ReceiptId, textBoxWorkstation.Text.Trim(), "Отмена на кассе", CancellationToken.None);
            labelCurrentReceipt.Text = $"Текущий чек: {result.ReceiptId} | статус: {result.Status}";
            textBoxOperationResult.Text = result.Message;
            textBoxTerminal.Text = _deviceNotificationService.ShowSuccessMessage("Оплата отменена. Начисления и списания не применены.");
            ClearPurchaseAfterWorkflow("Текущая покупка отменена. Ожидается следующий чек из очереди ERP.");
        });
    }

    private void ClearPurchaseAfterWorkflow(string message, string? terminalMessage = null)
    {
        _lastCalculation = null;
        _receiptStatusTimer.Stop();
        try { _receiptWatchCts?.Cancel(); } catch { }
        _receiptWatchCts = null;
        _operationCoordinator.ClearPurchase();
        _operationCoordinator.ClearCustomer();
        _currentCustomer = null;
        textBoxPurchaseCustomerPhone.Clear();
        labelPurchaseCustomerInfo.Text = "Клиент для текущей покупки не выбран";
        labelIncomingPurchase.Text = "Ожидается информация о покупке из очереди ERP.";
        labelCurrentReceipt.Text = "Текущий чек ERP: —";
        dataGridViewReceiptItems.DataSource = new List<ReceiptItemRow>();
        textBoxCouponCode.Clear();
        numericRequestedBonuses.Value = 0;
        UpdateRequestedBonusesLimit();
        if (terminalMessage is null)
        {
            _deviceNotificationService.ClearTerminal();
            textBoxTerminal.Text = string.Empty;
        }
        else
        {
            textBoxTerminal.Text = terminalMessage;
        }
        textBoxOperationResult.Text = message;
        ApplyWorkflowState();
    }

    private async void ReceiptStatusTimer_Tick(object? sender, EventArgs e)
    {
        if (_lastCalculation is null)
            return;

        await TryProcessReceiptStatusAsync(_lastCalculation.ReceiptId, CancellationToken.None);
    }

    private void StartReceiptWatcher(int receiptId)
    {
        try { _receiptWatchCts?.Cancel(); } catch { }
        _receiptWatchCts = new CancellationTokenSource();
        var token = _receiptWatchCts.Token;
        _ = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested && !_closing)
            {
                try
                {
                    var completed = await TryProcessReceiptStatusAsync(receiptId, token);
                    if (completed)
                        break;
                }
                catch
                {
                }

                try
                {
                    await Task.Delay(1000, token);
                }
                catch
                {
                    break;
                }
            }
        }, token);
    }

    private async Task<bool> TryProcessReceiptStatusAsync(int receiptId, CancellationToken cancellationToken)
    {
        try
        {
            var receipt = await _purchaseWorkflowService.GetReceiptStatusAsync(receiptId, cancellationToken);
            if (IsDisposed || _closing)
                return true;

            if (InvokeRequired)
            {
                await InvokeAsync(async () => await ApplyReceiptStatusAsync(receipt));
            }
            else
            {
                await ApplyReceiptStatusAsync(receipt);
            }

            return string.Equals(receipt.Status, "Confirmed", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(receipt.Status, "RolledBack", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(receipt.Status, "Failed", StringComparison.OrdinalIgnoreCase);
        }
        catch (OperationCanceledException)
        {
            return true;
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !_closing)
            {
                try
                {
                    if (InvokeRequired)
                    {
                        BeginInvoke(() => textBoxOperationResult.Text = $"Ожидание статуса ERP продолжается: {ex.Message}");
                    }
                    else
                    {
                        textBoxOperationResult.Text = $"Ожидание статуса ERP продолжается: {ex.Message}";
                    }
                }
                catch { }
            }
            return false;
        }
    }

    private void ShowCouponsSentToPrintMessage(int couponsCount)
    {
        if (couponsCount <= 0)
            return;

        var message = couponsCount == 1
            ? "Купон отправлен в очередь печати."
            : $"Купоны отправлены в очередь печати: {couponsCount}.";

        MessageBox.Show(this, message, "Печать купонов", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task<string?> TryPrintCouponsFromStatusAsync(IReadOnlyCollection<CouponModel> couponsToPrint, CancellationToken cancellationToken)
    {
        if (couponsToPrint.Count == 0)
            return null;

        try
        {
            await _receiptPrinterAdapter.PrintCouponsAsync(couponsToPrint, cancellationToken);
            ShowCouponsSentToPrintMessage(couponsToPrint.Count);
            return $"Купоны отправлены в очередь печати: {couponsToPrint.Count}.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return $"Купоны не удалось отправить в очередь печати: {ex.Message}";
        }
    }

    private static IReadOnlyCollection<CouponModel> GetCouponsFromReceiptStatus(ReceiptStatusModel receipt)
    {
        if (string.IsNullOrWhiteSpace(receipt.CouponPrintJson))
            return Array.Empty<CouponModel>();

        try
        {
            return DeserializeCoupons(receipt.CouponPrintJson);
        }
        catch
        {
            return Array.Empty<CouponModel>();
        }
    }

    private static IReadOnlyCollection<CouponModel> DeserializeCoupons(string json)
    {
        using var document = JsonDocument.Parse(json);
        return DeserializeCoupons(document.RootElement);
    }

    private static IReadOnlyCollection<CouponModel> DeserializeCoupons(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Array:
                var coupons = element.Deserialize<List<CouponModel>>(CouponJsonOptions);
                return coupons is null ? Array.Empty<CouponModel>() : coupons;

            case JsonValueKind.Object:
                var coupon = element.Deserialize<CouponModel>(CouponJsonOptions);
                return coupon is null ? Array.Empty<CouponModel>() : new[] { coupon };

            case JsonValueKind.String:
                var nestedJson = element.GetString();
                return string.IsNullOrWhiteSpace(nestedJson)
                    ? Array.Empty<CouponModel>()
                    : DeserializeCoupons(nestedJson);

            default:
                return Array.Empty<CouponModel>();
        }
    }

    private static readonly JsonSerializerOptions CouponJsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private async Task ApplyReceiptStatusAsync(ReceiptStatusModel receipt)
    {
        labelCurrentReceipt.Text = $"Текущий чек ERP: {receipt.Id} | статус: {receipt.Status}";

        if (string.Equals(receipt.Status, "Confirmed", StringComparison.OrdinalIgnoreCase))
        {
            _receiptStatusTimer.Stop();
            var customer = !string.IsNullOrWhiteSpace(textBoxPurchaseCustomerPhone.Text)
                ? await _customerCardService.SearchAsync(textBoxPurchaseCustomerPhone.Text.Trim(), CancellationToken.None)
                : null;
            if (customer is not null)
                await SetCurrentCustomerAsync(customer, updatePurchasePhone: true, updateOpsPhone: true, refreshTerminal: false);

            var couponsToPrint = GetCouponsFromReceiptStatus(receipt);
            var printMessage = await TryPrintCouponsFromStatusAsync(couponsToPrint, CancellationToken.None);

            var message = customer is null
                ? "Касса подтвердила оплату. Бонусы и купоны зафиксированы. Ожидается следующая покупка из очереди ERP."
                : $"Касса подтвердила оплату. Новый баланс: {customer.BonusBalance:0.##}. Ожидается следующая покупка из очереди ERP.";
            if (!string.IsNullOrWhiteSpace(printMessage))
                message += $"\r\n{printMessage}";

            var terminal = customer is null
                ? _deviceNotificationService.ShowSuccessMessage("Оплата завершена. Бонусы зафиксированы.")
                : _deviceNotificationService.ShowSuccessMessage($"Оплата завершена. Баланс: {customer.BonusBalance:0.##}.");
            ClearPurchaseAfterWorkflow(message, terminal);
        }
        else if (string.Equals(receipt.Status, "RolledBack", StringComparison.OrdinalIgnoreCase) || string.Equals(receipt.Status, "Failed", StringComparison.OrdinalIgnoreCase))
        {
            _receiptStatusTimer.Stop();
            var reason = string.IsNullOrWhiteSpace(receipt.LastError)
                ? "Причина не указана."
                : receipt.LastError.Trim();
            var message = string.Equals(receipt.Status, "Failed", StringComparison.OrdinalIgnoreCase)
                ? $"Расчёт или подтверждение лояльности завершились ошибкой. Причина: {reason}\r\nПокупка сброшена. Ожидается следующая покупка из очереди ERP."
                : $"Касса отклонила оплату. Причина: {reason}\r\nПокупка сброшена. Ожидается следующая покупка из очереди ERP.";
            ClearPurchaseAfterWorkflow(message, _deviceNotificationService.ShowSuccessMessage($"Оплата не прошла. {reason}"));
        }
    }


    private void UpdateRequestedBonusesLimit()
    {
        var maxByReceipt = _operationCoordinator.CurrentPurchase is null
            ? 0m
            : Math.Max(0m, _operationCoordinator.CurrentPurchase.InitialAmount - 1m);
        var maxByBalance = _currentCustomer?.BonusBalance ?? maxByReceipt;
        var max = Math.Min(maxByReceipt, maxByBalance);

        numericRequestedBonuses.Maximum = Math.Max(0m, Math.Min(100000m, max));
        if (numericRequestedBonuses.Value > numericRequestedBonuses.Maximum)
        {
            numericRequestedBonuses.Value = numericRequestedBonuses.Maximum;
        }
    }

    private IReadOnlyCollection<PurchaseItemInput> BuildItemsFromGrid()
    {
        var list = new List<PurchaseItemInput>();
        foreach (DataGridViewRow row in dataGridViewReceiptItems.Rows)
        {
            if (row.IsNewRow)
                continue;

            if (row.DataBoundItem is ReceiptItemRow item)
            {
                list.Add(new PurchaseItemInput(item.ProductId, item.Quantity, item.Price, item.CategoryId));
                continue;
            }

            var productId = Convert.ToInt32(row.Cells[nameof(ReceiptItemRow.ProductId)].Value ?? 0);
            var quantity = Convert.ToDecimal(row.Cells[nameof(ReceiptItemRow.Quantity)].Value ?? 0m);
            var price = Convert.ToDecimal(row.Cells[nameof(ReceiptItemRow.Price)].Value ?? 0m);
            int? categoryId = row.Cells[nameof(ReceiptItemRow.CategoryId)].Value is null ? null : Convert.ToInt32(row.Cells[nameof(ReceiptItemRow.CategoryId)].Value);
            list.Add(new PurchaseItemInput(productId, quantity, price, categoryId));
        }
        return list;
    }
}
