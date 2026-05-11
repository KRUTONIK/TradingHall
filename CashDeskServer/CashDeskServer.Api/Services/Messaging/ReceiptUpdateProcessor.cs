using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Messaging;
using CashDeskServer.Api.Services.Audit;
using Microsoft.Extensions.Logging;

namespace CashDeskServer.Api.Services.Messaging;

public sealed class ReceiptUpdateProcessor : IReceiptUpdateProcessor
{
    private readonly ILocalCashDeskStorage _storage;
    private readonly ICashOperationLogger _operationLogger;
    private readonly ILogger<ReceiptUpdateProcessor> _logger;

    public ReceiptUpdateProcessor(
        ILocalCashDeskStorage storage,
        ICashOperationLogger operationLogger,
        ILogger<ReceiptUpdateProcessor> logger)
    {
        _storage = storage;
        _operationLogger = operationLogger;
        _logger = logger;
    }

    public async Task<ReceiptUpdateProcessingResult> ProcessAsync(
        ErpReceiptUpdatedEvent receiptEvent,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Получено событие по чеку: messageId={MessageId}, correlationId={CorrelationId}, receiptId={ReceiptId}, status={Status}, initialAmount={InitialAmount}, finalAmount={FinalAmount}, terminalInfo={TerminalInfo}, source={Source}",
            receiptEvent.MessageId,
            receiptEvent.CorrelationId,
            receiptEvent.ReceiptId,
            receiptEvent.Status,
            receiptEvent.InitialAmount,
            receiptEvent.FinalAmount,
            receiptEvent.TerminalInfo,
            "ERP/RabbitMQ");

        if (string.IsNullOrWhiteSpace(receiptEvent.MessageId))
        {
            return new ReceiptUpdateProcessingResult(false, false, null, "В событии нет messageId");
        }

        var isProcessed = await _storage.IsReceiptEventProcessedAsync(receiptEvent.MessageId, cancellationToken);
        if (isProcessed)
        {
            return new ReceiptUpdateProcessingResult(false, true, null, "Событие уже было обработано");
        }

        var before = await _storage.FindReceiptForEventAsync(
            receiptEvent.CorrelationId,
            receiptEvent.ReceiptId,
            cancellationToken);
        _logger.LogInformation(
            "Проверяем локальный чек для события: found={Found}, oldStatus={OldStatus}",
            before is not null,
            before?.Status ?? "-");

        var receipt = await _storage.ApplyReceiptUpdatedEventAsync(receiptEvent, cancellationToken);
        if (receipt is null)
        {
            var diagnostics = await _storage.GetActiveReceiptDiagnosticsAsync(cancellationToken);
            var diagnosticsText = diagnostics.Count == 0
                ? "активных локальных чеков нет"
                : string.Join("; ", diagnostics.Select(x =>
                    $"localReceiptId={x.LocalReceiptId}, erpReceiptId={x.ErpReceiptId}, correlationId={x.CorrelationId ?? "-"}, status={x.Status}"));

            _logger.LogWarning(
                "Не найден локальный чек для события ERP. CorrelationId: {CorrelationId}, ReceiptId: {ReceiptId}. Активные чеки: {ActiveReceipts}",
                receiptEvent.CorrelationId,
                receiptEvent.ReceiptId,
                diagnosticsText);

            await _storage.RegisterReceiptEventAsync(
                receiptEvent.MessageId,
                receiptEvent.CorrelationId,
                "not-found",
                cancellationToken);

            return new ReceiptUpdateProcessingResult(false, true, null, "Локальный чек для события не найден, событие пропущено");
        }

        var eventKind = receiptEvent.Status switch
        {
            "Calculated" or "LoyaltyCalculated" or "Ready" or "ReadyForPayment" => "финальное для расчёта",
            "Failed" or "LoyaltyFailed" or "Error" => "ошибка расчёта",
            _ => "промежуточное"
        };
        _logger.LogInformation(
            "Событие по чеку обработано: localReceiptId={LocalReceiptId}, oldStatus={OldStatus}, newStatus={NewStatus}, eventKind={EventKind}",
            receipt.LocalReceiptId,
            before?.Status ?? "-",
            receipt.Status,
            eventKind);

        if (eventKind == "ошибка расчёта" && before is not null && receipt.Status == before.Status)
        {
            _logger.LogInformation(
                "Старое событие ошибки расчёта проигнорировано: localReceiptId={LocalReceiptId}, status={Status}, messageId={MessageId}",
                receipt.LocalReceiptId,
                receipt.Status,
                receiptEvent.MessageId);
        }

        var isRegistered = await _storage.RegisterReceiptEventAsync(
            receiptEvent.MessageId,
            receiptEvent.CorrelationId,
            receipt.LocalReceiptId,
            cancellationToken);
        if (!isRegistered)
        {
            return new ReceiptUpdateProcessingResult(false, true, receipt.LocalReceiptId, "Событие уже было обработано");
        }

        var operationType = receiptEvent.Status switch
        {
            "Calculated" or "LoyaltyCalculated" or "Ready" or "ReadyForPayment" => "ReceiptCalculated",
            "Confirmed" or "Synced" => "SyncCompleted",
            "Failed" or "LoyaltyFailed" or "Error" => "SyncFailed",
            "RolledBack" or "PaymentCancelled" => "ReceiptRolledBack",
            "WaitingForLoyalty" or "CalculationRequested" or "SentToErp" => "SyncQueued",
            _ => "SyncQueued"
        };

        var description = receiptEvent.Status switch
        {
            "Calculated" or "LoyaltyCalculated" or "Ready" or "ReadyForPayment" => "Чек обновлён из ERP и готов к оплате",
            "Confirmed" or "Synced" => "Синхронизация выполнена",
            "Failed" or "LoyaltyFailed" or "Error" => "Ошибка синхронизации",
            "RolledBack" or "PaymentCancelled" => "Оплата отменена",
            "WaitingForLoyalty" or "CalculationRequested" or "SentToErp" => "Чек отправлен в ERP, ждём обработку лояльности",
            _ => "Чек обновлён из ERP"
        };

        await _operationLogger.LogAsync(
            operationType,
            description,
            receipt.ShiftId,
            receipt.LocalReceiptId,
            new
            {
                receiptEvent.MessageId,
                receiptEvent.CorrelationId,
                receiptEvent.ReceiptId,
                receiptEvent.Status,
                receiptEvent.ErrorMessage
            },
            cancellationToken);

        return new ReceiptUpdateProcessingResult(true, false, receipt.LocalReceiptId, "Событие обработано");
    }
}
