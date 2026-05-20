using System.Linq.Expressions;
using CashDeskServer.Api.Infrastructure.Persistence.Entities;
using CashDeskServer.Api.Models.Admin;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.EmailReceipts;
using CashDeskServer.Api.Models.Fiscal;
using CashDeskServer.Api.Models.Invoices;
using CashDeskServer.Api.Models.Messaging;
using CashDeskServer.Api.Models.Shifts;
using Microsoft.EntityFrameworkCore;

namespace CashDeskServer.Api.Infrastructure.Persistence;

public sealed class EfLocalCashDeskStorage : ILocalCashDeskStorage
{
    private readonly CashDeskLocalDbContext _db;

    public EfLocalCashDeskStorage(CashDeskLocalDbContext db)
    {
        _db = db;
    }

    public async Task<CashShift?> GetCurrentShiftAsync(string workstationCode, CancellationToken cancellationToken)
    {
        var shift = await _db.CashShifts
            .AsNoTracking()
            .Where(x => x.WorkstationCode == workstationCode && x.Status == "Open")
            .OrderByDescending(x => x.OpenedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return shift is null ? null : ToShift(shift);
    }

    public async Task<CashShift?> GetLastShiftAsync(string workstationCode, CancellationToken cancellationToken)
    {
        var shift = await _db.CashShifts
            .AsNoTracking()
            .Where(x => x.WorkstationCode == workstationCode)
            .OrderByDescending(x => x.OpenedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return shift is null ? null : ToShift(shift);
    }

    public async Task<CashShift> OpenShiftAsync(
        string? cashierLogin,
        string? cashierName,
        string workstationCode,
        CancellationToken cancellationToken)
    {
        var hasOpenShift = await _db.CashShifts
            .AnyAsync(x => x.WorkstationCode == workstationCode && x.Status == "Open", cancellationToken);

        if (hasOpenShift)
        {
            throw new InvalidOperationException("Смена уже открыта");
        }

        var shift = new CashShiftEntity
        {
            ShiftId = Guid.NewGuid().ToString("N"),
            CashierLogin = cashierLogin,
            CashierName = cashierName,
            WorkstationCode = workstationCode,
            OpenedAt = DateTime.UtcNow,
            Status = "Open"
        };

        _db.CashShifts.Add(shift);
        await _db.SaveChangesAsync(cancellationToken);
        return ToShift(shift);
    }

    public async Task<CloseShiftResult> CloseShiftAsync(string workstationCode, CancellationToken cancellationToken)
    {
        var shift = await _db.CashShifts
            .Where(x => x.WorkstationCode == workstationCode && x.Status == "Open")
            .OrderByDescending(x => x.OpenedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (shift is null)
        {
            throw new InvalidOperationException("Сейчас нет открытой смены");
        }

        var hasUnfinishedReceipts = await _db.LocalReceipts.AnyAsync(x =>
            x.ShiftId == shift.ShiftId
            && (x.Status == "Draft"
                || x.Status == "SentToErp"
                || x.Status == "WaitingForLoyalty"
                || x.Status == "ReadyForPayment"
                || x.Status == "PaymentInProgress"
                || x.Status == "PartiallyPaid"
                || x.Status == "Failed"
                || ((x.Status == "Paid" || x.Status == "CompletedOffline") && x.SyncStatus != "Synced")),
            cancellationToken);

        if (hasUnfinishedReceipts)
        {
            throw new InvalidOperationException("Нельзя закрыть смену, пока есть незавершённые или несинхронизированные чеки");
        }

        shift.TotalReceipts = await _db.LocalReceipts.CountAsync(x =>
            x.ShiftId == shift.ShiftId
            && (x.Status == "Confirmed"
                || x.Status == "Fiscalized"
                || x.Status == "Synced"
                || x.Status == "CompletedOffline"
                || (x.Status == "Paid" && x.SyncStatus == "Synced")),
            cancellationToken);

        var closeReceiptAmounts = await _db.LocalReceipts
            .Where(x => x.ShiftId == shift.ShiftId
                && (x.Status == "Confirmed"
                    || x.Status == "Fiscalized"
                    || x.Status == "Synced"
                    || x.Status == "CompletedOffline"
                    || (x.Status == "Paid" && x.SyncStatus == "Synced")))
            .Select(x => x.FinalAmount)
            .ToListAsync(cancellationToken);

        shift.TotalAmount = closeReceiptAmounts.Sum();

        shift.ClosedAt = DateTime.UtcNow;
        shift.Status = "Closed";
        await _db.SaveChangesAsync(cancellationToken);

        return new CloseShiftResult(
            shift.ShiftId,
            shift.OpenedAt,
            shift.ClosedAt,
            shift.TotalReceipts,
            shift.TotalAmount);
    }

    public async Task<IReadOnlyCollection<LocalReceiptHistoryItem>> GetShiftReceiptsAsync(
        string workstationCode,
        CancellationToken cancellationToken)
    {
        var shift = await _db.CashShifts
            .AsNoTracking()
            .Where(x => x.WorkstationCode == workstationCode)
            .OrderByDescending(x => x.OpenedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (shift is null)
        {
            throw new InvalidOperationException("Сейчас нет открытой смены");
        }

        var receipts = await _db.LocalReceipts
            .AsNoTracking()
            .Include(x => x.Items)
            .Include(x => x.Payments)
            .Where(x => x.ShiftId == shift.ShiftId)
            .OrderBy(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

        return receipts.Select(ToHistoryItem).ToList();
    }

    public async Task<LocalReceipt> CreateDraftReceiptAsync(
        CreateDraftReceiptRequest request,
        string shiftId,
        string? cashierLogin,
        string? cashierName,
        string workstationCode,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var receipt = new LocalReceiptEntity
        {
            LocalReceiptId = Guid.NewGuid().ToString("N"),
            ShiftId = shiftId,
            CashierLogin = cashierLogin,
            CashierName = cashierName,
            WorkstationCode = workstationCode,
            Status = "Draft",
            CustomerPhone = request.CustomerPhone,
            RequestedBonuses = request.RequestedBonuses,
            CreatedAt = now,
            UpdatedAt = now,
            FiscalStatus = "NotFiscalized",
            SyncStatus = "NotRequired"
        };

        _db.LocalReceipts.Add(receipt);
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(receipt.LocalReceiptId, null, cancellationToken))!;
    }

    public async Task<LocalReceipt> AddDraftItemAsync(
        string localReceiptId,
        ErpProductDto product,
        decimal quantity,
        CancellationToken cancellationToken)
    {
        if (quantity <= 0)
        {
            throw new InvalidOperationException("Количество товара должно быть больше нуля");
        }

        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);
        EnsureDraftStatus(receipt, "Добавлять товары можно только в черновик чека");

        var item = receipt.Items.FirstOrDefault(x => x.ProductId == product.Id);
        if (item is null)
        {
            receipt.Items.Add(new LocalReceiptItemEntity
            {
                LocalReceiptId = receipt.LocalReceiptId,
                ProductId = product.Id,
                ProductName = product.Name,
                Barcode = product.Barcode,
                Quantity = quantity,
                Price = product.Price,
                LineTotal = quantity * product.Price
            });
        }
        else
        {
            item.ProductName = product.Name;
            item.Barcode = product.Barcode ?? item.Barcode;
            item.Quantity += quantity;
            item.Price = product.Price;
            item.LineTotal = item.Quantity * item.Price;
        }

        RecalculateDraftTotals(receipt);
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task<LocalReceipt> UpdateDraftItemQuantityAsync(
        string localReceiptId,
        int productId,
        decimal quantity,
        CancellationToken cancellationToken)
    {
        if (quantity <= 0)
        {
            throw new InvalidOperationException("Количество товара должно быть больше нуля");
        }

        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);
        EnsureDraftStatus(receipt, "Изменять товары можно только в черновике чека");

        var item = receipt.Items.FirstOrDefault(x => x.ProductId == productId);
        if (item is null)
        {
            throw new InvalidOperationException("Позиция чека не найдена");
        }

        item.Quantity = quantity;
        item.LineTotal = item.Quantity * item.Price;

        RecalculateDraftTotals(receipt);
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task<LocalReceipt> DeleteDraftItemAsync(
        string localReceiptId,
        int productId,
        CancellationToken cancellationToken)
    {
        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);
        EnsureDraftStatus(receipt, "Удалять товары можно только из черновика чека");

        var item = receipt.Items.FirstOrDefault(x => x.ProductId == productId);
        if (item is null)
        {
            throw new InvalidOperationException("Позиция чека не найдена");
        }

        _db.LocalReceiptItems.Remove(item);
        receipt.Items.Remove(item);

        RecalculateDraftTotals(receipt);
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task<LocalReceipt> MarkDraftCalculatedAsync(
        string localReceiptId,
        CalculateReceiptResult erpResult,
        CancellationToken cancellationToken,
        string? customerPhone = null,
        decimal requestedBonuses = 0m)
    {
        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);
        if (receipt.Status != "Draft" && receipt.Status != "WaitingForLoyalty" && receipt.Status != "SentToErp")
        {
            throw new InvalidOperationException("Рассчитать можно только черновик чека");
        }

        if (receipt.Items.Count == 0)
        {
            throw new InvalidOperationException("В чеке нет товаров");
        }

        receipt.ErpReceiptId = erpResult.ReceiptId;
        receipt.CustomerPhone = string.IsNullOrWhiteSpace(customerPhone) ? null : customerPhone.Trim();
        receipt.RequestedBonuses = requestedBonuses;
        receipt.FinalAmount = erpResult.FinalAmount;
        receipt.Status = "ReadyForPayment";
        receipt.IsOfflineCreated = false;
        receipt.SyncStatus = "NotRequired";
        receipt.LastSyncError = null;
        receipt.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task<LocalReceipt> MarkReceiptWaitingForLoyaltyAsync(
        string localReceiptId,
        string correlationId,
        CancellationToken cancellationToken,
        int? erpReceiptId = null)
    {
        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);
        if (receipt.Status == "ReadyForPayment")
        {
            return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
        }

        if (receipt.Status is not ("Draft" or "SentToErp" or "WaitingForLoyalty"))
        {
            throw new InvalidOperationException("Отправить в ERP можно только черновик чека");
        }

        if (receipt.Items.Count == 0)
        {
            throw new InvalidOperationException("В чеке нет товаров");
        }

        receipt.Status = "WaitingForLoyalty";
        receipt.CorrelationId = correlationId;
        if (erpReceiptId.HasValue && erpReceiptId.Value > 0)
        {
            receipt.ErpReceiptId = erpReceiptId.Value;
        }

        receipt.LastSyncError = null;
        receipt.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task<LocalReceipt> MarkReceiptReadyForOfflinePaymentAsync(
        string localReceiptId,
        string message,
        CancellationToken cancellationToken)
    {
        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);
        if (receipt.Status is not ("Draft" or "SentToErp" or "WaitingForLoyalty"))
        {
            throw new InvalidOperationException("Рассчитать можно только черновик чека");
        }

        if (receipt.Items.Count == 0)
        {
            throw new InvalidOperationException("В чеке нет товаров");
        }

        receipt.ErpReceiptId = 0;
        receipt.FinalAmount = receipt.InitialAmount;
        receipt.RequestedBonuses = 0m;
        receipt.Status = "ReadyForPayment";
        receipt.IsOfflineCreated = true;
        receipt.SyncStatus = "Pending";
        receipt.SyncTryCount = 0;
        receipt.LastSyncError = message;
        receipt.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task<LocalReceipt> MarkReceiptReadyWithoutLoyaltyAsync(
        string localReceiptId,
        CancellationToken cancellationToken)
    {
        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);
        if (receipt.Status is not ("Draft" or "ReadyForPayment"))
        {
            throw new InvalidOperationException("Рассчитать без лояльности можно только черновик чека");
        }

        if (receipt.Items.Count == 0)
        {
            throw new InvalidOperationException("В чеке нет товаров");
        }

        receipt.ErpReceiptId = 0;
        receipt.CorrelationId = $"mobile-no-loyalty-{receipt.LocalReceiptId}";
        receipt.FinalAmount = receipt.InitialAmount;
        receipt.RequestedBonuses = 0m;
        receipt.Status = "ReadyForPayment";
        receipt.IsOfflineCreated = true;
        receipt.SyncStatus = "Pending";
        receipt.SyncTryCount = 0;
        receipt.LastSyncError = "Чек будет отправлен в ERP через offline import";
        receipt.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task<LocalReceipt> MarkReceiptFailedAsync(
        string localReceiptId,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);
        receipt.Status = "Failed";
        receipt.LastSyncError = errorMessage;
        receipt.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task<bool> IsReceiptEventProcessedAsync(
        string messageId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(messageId))
        {
            return false;
        }

        return await _db.ProcessedReceiptEvents
            .AnyAsync(x => x.MessageId == messageId, cancellationToken);
    }

    public async Task<bool> RegisterReceiptEventAsync(
        string messageId,
        string? correlationId,
        string localReceiptId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(messageId))
        {
            messageId = Guid.NewGuid().ToString("N");
        }

        var exists = await _db.ProcessedReceiptEvents
            .AnyAsync(x => x.MessageId == messageId, cancellationToken);

        if (exists)
        {
            return false;
        }

        _db.ProcessedReceiptEvents.Add(new ProcessedReceiptEventEntity
        {
            MessageId = messageId,
            CorrelationId = correlationId,
            LocalReceiptId = localReceiptId,
            ProcessedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<LocalReceipt?> FindReceiptForEventAsync(
        string? correlationId,
        int erpReceiptId,
        CancellationToken cancellationToken)
    {
        LocalReceiptEntity? receipt = null;

        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            receipt = await _db.LocalReceipts
                .AsNoTracking()
                .Include(x => x.Items)
                .Include(x => x.Payments)
                .FirstOrDefaultAsync(x => x.CorrelationId == correlationId, cancellationToken);
        }

        if (receipt is null && erpReceiptId > 0)
        {
            receipt = await _db.LocalReceipts
                .AsNoTracking()
                .Include(x => x.Items)
                .Include(x => x.Payments)
                .FirstOrDefaultAsync(x => x.ErpReceiptId == erpReceiptId, cancellationToken);
        }

        return receipt is null ? null : ToReceipt(receipt);
    }

    public async Task<IReadOnlyCollection<LocalReceiptEventDiagnostic>> GetActiveReceiptDiagnosticsAsync(
        CancellationToken cancellationToken)
    {
        return await _db.LocalReceipts
            .AsNoTracking()
            .Where(x => x.Status == "Draft"
                || x.Status == "SentToErp"
                || x.Status == "WaitingForLoyalty"
                || x.Status == "ReadyForPayment"
                || x.Status == "PaymentInProgress"
                || x.Status == "PartiallyPaid"
                || x.Status == "Paid"
                || x.Status == "Failed"
                || (x.Status == "CompletedOffline" && x.SyncStatus != "Synced")
                || ((x.Status == "Confirmed" || x.Status == "Fiscalized") && x.SyncStatus != "Synced"))
            .OrderByDescending(x => x.UpdatedAt)
            .Select(x => new LocalReceiptEventDiagnostic(
                x.LocalReceiptId,
                x.ErpReceiptId,
                x.CorrelationId,
                x.Status))
            .ToListAsync(cancellationToken);
    }

    public async Task<LocalReceipt?> ApplyReceiptUpdatedEventAsync(
        ErpReceiptUpdatedEvent receiptEvent,
        CancellationToken cancellationToken)
    {
        LocalReceiptEntity? receipt = null;

        if (!string.IsNullOrWhiteSpace(receiptEvent.CorrelationId))
        {
            receipt = await _db.LocalReceipts
                .Include(x => x.Items)
                .Include(x => x.Payments)
                .FirstOrDefaultAsync(x => x.CorrelationId == receiptEvent.CorrelationId, cancellationToken);
        }

        if (receipt is null && receiptEvent.ReceiptId > 0)
        {
            receipt = await _db.LocalReceipts
                .Include(x => x.Items)
                .Include(x => x.Payments)
                .FirstOrDefaultAsync(x => x.ErpReceiptId == receiptEvent.ReceiptId, cancellationToken);
        }

        if (receipt is null)
        {
            return null;
        }

        receipt.ErpReceiptId = receiptEvent.ReceiptId > 0 ? receiptEvent.ReceiptId : receipt.ErpReceiptId;
        receipt.LastReceiptEventMessageId = receiptEvent.MessageId;
        receipt.UpdatedAt = receiptEvent.UpdatedAt == default ? DateTime.UtcNow : receiptEvent.UpdatedAt;

        if (receiptEvent.InitialAmount > 0)
        {
            receipt.InitialAmount = receiptEvent.InitialAmount;
        }

        switch (receiptEvent.Status)
        {
            case "Calculated":
            case "LoyaltyCalculated":
            case "Ready":
            case "ReadyForPayment":
                if (receiptEvent.FinalAmount > 0)
                {
                    receipt.FinalAmount = receiptEvent.FinalAmount;
                }

                receipt.Status = "ReadyForPayment";
                receipt.SyncStatus = "NotRequired";
                receipt.LastSyncError = null;
                break;

            case "WaitingForLoyalty":
            case "CalculationRequested":
            case "SentToErp":
                receipt.Status = "WaitingForLoyalty";
                receipt.SyncStatus = "NotRequired";
                receipt.LastSyncError = null;
                break;

            case "Confirmed":
            case "Synced":
                if (receiptEvent.FinalAmount > 0)
                {
                    receipt.FinalAmount = receiptEvent.FinalAmount;
                }

                receipt.Status = "Confirmed";
                receipt.SyncStatus = "Synced";
                receipt.LastSyncError = null;
                receipt.SyncedAt = DateTime.UtcNow;
                await RecalculateShiftTotalsAsync(receipt.ShiftId, cancellationToken);
                break;

            case "RolledBack":
            case "PaymentCancelled":
                receipt.Status = "PaymentCancelled";
                receipt.SyncStatus = "Synced";
                receipt.LastSyncError = null;
                receipt.SyncedAt = DateTime.UtcNow;
                break;

            case "Failed":
            case "LoyaltyFailed":
            case "Error":
                if (ShouldIgnoreFailedCalculationEvent(receipt))
                {
                    receipt.LastSyncError ??= NormalizeReceiptEventError(receiptEvent.ErrorMessage);
                    break;
                }

                receipt.Status = "Failed";
                receipt.LastSyncError = NormalizeReceiptEventError(receiptEvent.ErrorMessage);
                break;

            default:
                receipt.Status = receiptEvent.Status;
                break;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(receipt.LocalReceiptId, null, cancellationToken))!;
    }

    private static bool ShouldIgnoreFailedCalculationEvent(LocalReceiptEntity receipt)
    {
        return receipt.Status is "ReadyForPayment"
            or "PaymentInProgress"
            or "PartiallyPaid"
            or "Paid"
            or "CompletedOffline"
            or "Confirming"
            or "Confirmed"
            or "Fiscalized"
            or "SyncPending"
            or "SyncFailed"
            or "Synced";
    }

    private static string NormalizeReceiptEventError(string? errorMessage)
    {
        if (string.IsNullOrWhiteSpace(errorMessage))
        {
            return "Не пришло обновление по чеку";
        }

        return errorMessage.Contains("Телефон клиента обязателен", StringComparison.OrdinalIgnoreCase)
            ? "Лояльность не смогла обработать чек. Проверьте модуль лояльности или настройки ERP."
            : errorMessage;
    }

    public async Task<LocalReceipt> SaveCalculatedReceiptAsync(
        CashCalculateRequest request,
        CalculateReceiptResult erpResult,
        string shiftId,
        string? cashierLogin,
        string? cashierName,
        string workstationCode,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var receipt = new LocalReceiptEntity
        {
            LocalReceiptId = Guid.NewGuid().ToString("N"),
            ShiftId = shiftId,
            CashierLogin = cashierLogin,
            CashierName = cashierName,
            WorkstationCode = workstationCode,
            ErpReceiptId = erpResult.ReceiptId,
            Status = "ReadyForPayment",
            CustomerPhone = request.CustomerPhone,
            InitialAmount = request.InitialAmount,
            FinalAmount = erpResult.FinalAmount,
            RequestedBonuses = request.RequestedBonuses,
            CreatedAt = now,
            UpdatedAt = now,
            FiscalStatus = "NotFiscalized",
            SyncStatus = "NotRequired",
            Items = (request.Items ?? Array.Empty<CashItemRequest>())
                .Select(x => new LocalReceiptItemEntity
                {
                    ProductId = x.ProductId,
                    ProductName = x.ProductName,
                    Barcode = x.Barcode,
                    Quantity = x.Quantity,
                    Price = x.Price,
                    LineTotal = x.Quantity * x.Price
                })
                .ToList()
        };

        _db.LocalReceipts.Add(receipt);
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(receipt.LocalReceiptId, null, cancellationToken))!;
    }

    public async Task<LocalReceipt?> GetReceiptAsync(
        string? localReceiptId,
        int? erpReceiptId,
        CancellationToken cancellationToken)
    {
        var query = _db.LocalReceipts
            .AsNoTracking()
            .Include(x => x.Items)
            .Include(x => x.Payments)
            .AsQueryable();

        var receipt = !string.IsNullOrWhiteSpace(localReceiptId)
            ? await query.FirstOrDefaultAsync(x => x.LocalReceiptId == localReceiptId, cancellationToken)
            : erpReceiptId is null
                ? null
                : await query.FirstOrDefaultAsync(x => x.ErpReceiptId == erpReceiptId.Value, cancellationToken);

        return receipt is null ? null : ToReceipt(receipt);
    }

    public async Task<IReadOnlyCollection<LocalReceiptPaymentDto>> GetReceiptPaymentsAsync(
        string localReceiptId,
        CancellationToken cancellationToken)
    {
        var receiptExists = await _db.LocalReceipts.AnyAsync(
            x => x.LocalReceiptId == localReceiptId,
            cancellationToken);

        if (!receiptExists)
        {
            throw new InvalidOperationException("Чек не найден");
        }

        return await _db.LocalReceiptPayments
            .AsNoTracking()
            .Where(x => x.LocalReceiptId == localReceiptId)
            .OrderBy(x => x.PaidAt)
            .ThenBy(x => x.Id)
            .Select(x => new LocalReceiptPaymentDto(
                x.Id,
                x.LocalReceiptId,
                x.PaymentType,
                x.CertificateCode,
                x.Amount,
                x.ReceivedAmount,
                x.ChangeAmount,
                x.BurnedAmount,
                x.ExternalProvider,
                x.ExternalPaymentId,
                x.PaidAt))
            .ToListAsync(cancellationToken);
    }

    public Task<LocalReceipt> UpdateReceiptPaymentAsync(
        string localReceiptId,
        string paymentType,
        decimal amount,
        CancellationToken cancellationToken)
    {
        return UpdateReceiptPaymentAsync(localReceiptId, paymentType, amount, null, null, null, null, cancellationToken);
    }

    public async Task<LocalReceipt> UpdateReceiptPaymentAsync(
        string localReceiptId,
        string paymentType,
        decimal amount,
        string? certificateCode,
        decimal? receivedAmount,
        decimal? changeAmount,
        decimal? burnedAmount,
        CancellationToken cancellationToken)
    {
        return await UpdateReceiptPaymentAsync(
            localReceiptId,
            paymentType,
            amount,
            certificateCode,
            receivedAmount,
            changeAmount,
            burnedAmount,
            null,
            null,
            cancellationToken);
    }

    public async Task<LocalReceipt> UpdateReceiptPaymentAsync(
        string localReceiptId,
        string paymentType,
        decimal amount,
        string? certificateCode,
        decimal? receivedAmount,
        decimal? changeAmount,
        decimal? burnedAmount,
        string? externalProvider,
        string? externalPaymentId,
        CancellationToken cancellationToken)
    {
        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);

        if (amount <= 0)
        {
            throw new InvalidOperationException("Сумма оплаты должна быть больше нуля");
        }

        if (receipt.Status == "Paid")
        {
            throw new InvalidOperationException("Чек уже оплачен");
        }

        if (receipt.Status != "ReadyForPayment" && receipt.Status != "PartiallyPaid")
        {
            throw new InvalidOperationException("Чек ещё не готов к оплате");
        }

        var remainingAmount = receipt.FinalAmount - receipt.PaidAmount;
        if (amount > remainingAmount)
        {
            throw new InvalidOperationException("Сумма оплаты больше остатка");
        }

        receipt.Payments.Add(new LocalReceiptPaymentEntity
        {
            LocalReceiptId = receipt.LocalReceiptId,
            PaymentType = paymentType,
            CertificateCode = string.IsNullOrWhiteSpace(certificateCode) ? null : certificateCode.Trim(),
            Amount = amount,
            ReceivedAmount = receivedAmount,
            ChangeAmount = changeAmount,
            BurnedAmount = burnedAmount,
            ExternalProvider = string.IsNullOrWhiteSpace(externalProvider) ? null : externalProvider.Trim(),
            ExternalPaymentId = string.IsNullOrWhiteSpace(externalPaymentId) ? null : externalPaymentId.Trim(),
            PaidAt = DateTime.UtcNow
        });

        var paidAmount = receipt.Payments.Sum(x => x.Amount);
        var paymentTypes = receipt.Payments
            .Select(x => x.PaymentType)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        receipt.PaymentType = paymentTypes.Count == 1 ? paymentTypes[0] : "Mixed";
        receipt.PaidAmount = paidAmount;
        receipt.Status = paidAmount >= receipt.FinalAmount ? "Paid" : "PartiallyPaid";
        receipt.SyncStatus = receipt.IsOfflineCreated ? "Pending" : "NotRequired";
        receipt.LastSyncError = null;
        receipt.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task<ExternalPaymentDto> AddExternalPaymentAsync(
        string localReceiptId,
        string provider,
        string providerPaymentId,
        string? providerPaymentIntentId,
        string status,
        decimal amount,
        string currency,
        string? confirmationUrl,
        string? lastError,
        CancellationToken cancellationToken)
    {
        var receiptExists = await _db.LocalReceipts
            .AnyAsync(x => x.LocalReceiptId == localReceiptId, cancellationToken);
        if (!receiptExists)
        {
            throw new InvalidOperationException("Чек не найден");
        }

        var existing = await _db.ExternalPayments
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.ProviderPaymentId == providerPaymentId, cancellationToken);
        if (existing is not null)
        {
            return ToExternalPayment(existing);
        }

        var now = DateTime.UtcNow;
        var payment = new ExternalPaymentEntity
        {
            LocalReceiptId = localReceiptId,
            Provider = provider,
            ProviderPaymentId = providerPaymentId,
            ProviderPaymentIntentId = providerPaymentIntentId,
            Status = status,
            Amount = amount,
            Currency = currency,
            ConfirmationUrl = confirmationUrl,
            CreatedAt = now,
            UpdatedAt = now,
            LastError = lastError
        };

        _db.ExternalPayments.Add(payment);
        await _db.SaveChangesAsync(cancellationToken);
        return ToExternalPayment(payment);
    }

    public async Task<ExternalPaymentDto?> GetExternalPaymentAsync(
        string paymentId,
        CancellationToken cancellationToken)
    {
        var query = _db.ExternalPayments.AsNoTracking();
        ExternalPaymentEntity? payment = null;
        if (int.TryParse(paymentId, out var id))
        {
            payment = await query.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        }

        payment ??= await query.FirstOrDefaultAsync(
            x => x.ProviderPaymentId == paymentId,
            cancellationToken);

        return payment is null ? null : ToExternalPayment(payment);
    }

    public async Task<ExternalPaymentDto> UpdateExternalPaymentStatusAsync(
        string providerPaymentId,
        string? providerPaymentIntentId,
        string status,
        DateTime? paidAt,
        string? lastError,
        CancellationToken cancellationToken)
    {
        var payment = await _db.ExternalPayments
            .FirstOrDefaultAsync(x => x.ProviderPaymentId == providerPaymentId, cancellationToken);
        if (payment is null)
        {
            throw new InvalidOperationException("Платёж не найден");
        }

        payment.Status = status;
        payment.ProviderPaymentIntentId = string.IsNullOrWhiteSpace(providerPaymentIntentId)
            ? payment.ProviderPaymentIntentId
            : providerPaymentIntentId.Trim();
        payment.PaidAt = paidAt ?? payment.PaidAt;
        payment.LastError = lastError;
        payment.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return ToExternalPayment(payment);
    }

    public async Task<LocalReceipt> CancelReceiptAsync(string localReceiptId, CancellationToken cancellationToken)
    {
        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);

        if (receipt.Status == "PartiallyPaid")
        {
            throw new InvalidOperationException("Чек уже частично оплачен. Сначала выполните возврат оплаты.");
        }

        if (receipt.Status == "Paid" || receipt.Status == "Confirmed" || receipt.Status == "Fiscalized")
        {
            throw new InvalidOperationException("Этот чек уже завершён, отменить его нельзя");
        }

        receipt.Status = "RolledBack";
        receipt.SyncStatus = "Synced";
        receipt.LastSyncError = null;
        receipt.SyncedAt = DateTime.UtcNow;
        receipt.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task<LocalReceipt> MarkReceiptConfirmedAsync(string localReceiptId, CancellationToken cancellationToken)
    {
        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);

        if (receipt.Status == "Confirmed" || receipt.Status == "Fiscalized")
        {
            throw new InvalidOperationException("Покупка уже подтверждена");
        }

        if (receipt.Status != "Paid")
        {
            throw new InvalidOperationException("Сначала оплатите чек");
        }

        receipt.Status = "Confirmed";
        receipt.SyncStatus = "Synced";
        receipt.LastSyncError = null;
        receipt.SyncedAt = DateTime.UtcNow;
        receipt.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        await RecalculateShiftTotalsAsync(receipt.ShiftId, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task<LocalReceipt> MarkReceiptCompletedOfflineAsync(
        string localReceiptId,
        string message,
        CancellationToken cancellationToken)
    {
        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);

        if (receipt.Status == "CompletedOffline")
        {
            return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
        }

        if (receipt.Status != "Paid")
        {
            throw new InvalidOperationException("РЎРЅР°С‡Р°Р»Р° РѕРїР»Р°С‚РёС‚Рµ С‡РµРє");
        }

        receipt.Status = "CompletedOffline";
        receipt.SyncStatus = "Pending";
        receipt.LastSyncError = message;
        receipt.SyncTryCount = 0;
        receipt.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        await RecalculateShiftTotalsAsync(receipt.ShiftId, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task<LocalReceipt> MarkOfflineReceiptImportedAsync(
        string localReceiptId,
        int erpReceiptId,
        CancellationToken cancellationToken)
    {
        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);
        if (erpReceiptId > 0)
        {
            receipt.ErpReceiptId = erpReceiptId;
        }

        if (receipt.Status != "CompletedOffline")
        {
            receipt.Status = "CompletedOffline";
        }

        receipt.SyncStatus = "Synced";
        receipt.LastSyncError = null;
        receipt.SyncedAt = DateTime.UtcNow;
        receipt.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        await RecalculateShiftTotalsAsync(receipt.ShiftId, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task<LocalReceipt> MarkReceiptRolledBackAsync(string localReceiptId, CancellationToken cancellationToken)
    {
        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);

        if (receipt.Status == "Confirmed" || receipt.Status == "Fiscalized")
        {
            throw new InvalidOperationException("Покупка уже подтверждена");
        }

        receipt.Status = "RolledBack";
        receipt.SyncStatus = "Synced";
        receipt.LastSyncError = null;
        receipt.SyncedAt = DateTime.UtcNow;
        receipt.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task<LocalReceipt> MarkReceiptSyncPendingAsync(string localReceiptId, CancellationToken cancellationToken)
    {
        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);
        receipt.SyncStatus = "Pending";
        receipt.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task<LocalReceipt> UpdateFiscalInfoAsync(
        string localReceiptId,
        FiscalizationResult result,
        CancellationToken cancellationToken)
    {
        var receipt = await GetRequiredReceiptEntityAsync(localReceiptId, cancellationToken);

        if (!result.IsSuccess)
        {
            receipt.FiscalStatus = "FiscalizationFailed";
            receipt.FiscalErrorMessage = result.ErrorMessage;
            receipt.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
        }

        receipt.Status = "Fiscalized";
        receipt.FiscalStatus = "Fiscalized";
        receipt.SyncStatus = "Synced";
        receipt.FiscalNumber = result.FiscalNumber;
        receipt.FiscalDocumentNumber = result.FiscalDocumentNumber;
        receipt.FiscalSign = result.FiscalSign;
        receipt.FiscalizedAt = result.FiscalizedAt;
        receipt.FiscalErrorMessage = null;
        receipt.UpdatedAt = DateTime.UtcNow;
        await RecalculateShiftTotalsAsync(receipt.ShiftId, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        return (await GetReceiptAsync(localReceiptId, null, cancellationToken))!;
    }

    public async Task AddSyncQueueItemAsync(
        string localReceiptId,
        string operationType,
        string payloadJson,
        string? lastError,
        CancellationToken cancellationToken)
    {
        var existing = await _db.SyncQueue.FirstOrDefaultAsync(x =>
            x.LocalReceiptId == localReceiptId
            && x.OperationType == operationType
            && (x.Status == "Pending" || x.Status == "Processing"),
            cancellationToken);

        if (existing is not null)
        {
            existing.PayloadJson = payloadJson;
            existing.LastError = lastError;
            existing.Status = "Pending";
            existing.LastTryAt = DateTime.UtcNow;
            await UpdateReceiptSyncStateAsync(
                localReceiptId,
                null,
                "Pending",
                lastError,
                existing.TryCount,
                cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
            return;
        }

        _db.SyncQueue.Add(new SyncQueueItemEntity
        {
            LocalReceiptId = localReceiptId,
            OperationType = operationType,
            PayloadJson = payloadJson,
            Status = "Pending",
            LastError = lastError,
            CreatedAt = DateTime.UtcNow
        });

        await UpdateReceiptSyncStateAsync(
            localReceiptId,
            null,
            "Pending",
            lastError,
            0,
            cancellationToken);

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<SyncQueueItemDto>> GetPendingSyncItemsAsync(CancellationToken cancellationToken)
    {
        return await _db.SyncQueue
            .AsNoTracking()
            .Where(x => x.Status == "Pending" || x.Status == "Failed")
            .OrderBy(x => x.CreatedAt)
            .Select(x => new SyncQueueItemDto(
                x.Id,
                x.LocalReceiptId,
                x.OperationType,
                x.PayloadJson,
                x.Status,
                x.TryCount,
                x.LastError,
                x.CreatedAt,
                x.LastTryAt,
                x.CompletedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task MarkSyncQueueItemFailedAsync(
        int id,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        var item = await _db.SyncQueue.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new InvalidOperationException("Запись синхронизации не найдена");

        item.Status = "Failed";
        item.TryCount++;
        item.LastError = errorMessage;
        item.LastTryAt = DateTime.UtcNow;
        await UpdateReceiptSyncStateAsync(
            item.LocalReceiptId,
            null,
            "Failed",
            errorMessage,
            item.TryCount,
            cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkSyncQueueItemCompletedAsync(int id, CancellationToken cancellationToken)
    {
        var item = await _db.SyncQueue.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new InvalidOperationException("Запись синхронизации не найдена");

        item.Status = "Completed";
        item.LastError = null;
        item.LastTryAt = DateTime.UtcNow;
        item.CompletedAt = DateTime.UtcNow;
        await UpdateReceiptSyncStateAsync(
            item.LocalReceiptId,
            null,
            "Synced",
            null,
            item.TryCount,
            cancellationToken,
            item.CompletedAt);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> CountInvoicesForDateAsync(DateTime date, CancellationToken cancellationToken)
    {
        var dayStart = date.Date;
        var dayEnd = dayStart.AddDays(1);

        return await _db.LocalInvoices.CountAsync(
            x => x.CreatedAt >= dayStart && x.CreatedAt < dayEnd,
            cancellationToken);
    }

    public async Task<InvoiceDto> AddInvoiceAsync(InvoiceDto invoice, CancellationToken cancellationToken)
    {
        var existing = await _db.LocalInvoices
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.LocalReceiptId == invoice.LocalReceiptId, cancellationToken);

        if (existing is not null)
        {
            return ToInvoice(existing);
        }

        var entity = new LocalInvoiceEntity
        {
            InvoiceNumber = invoice.InvoiceNumber,
            LocalReceiptId = invoice.LocalReceiptId,
            ErpReceiptId = invoice.ErpReceiptId,
            ShiftId = invoice.ShiftId,
            CustomerPhone = invoice.CustomerPhone,
            CashierName = invoice.CashierName,
            WorkstationCode = invoice.WorkstationCode,
            TotalAmount = invoice.TotalAmount,
            CreatedAt = invoice.CreatedAt,
            PrintedAt = invoice.PrintedAt,
            Status = invoice.Status,
            InvoiceText = invoice.InvoiceText
        };

        _db.LocalInvoices.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return ToInvoice(entity);
    }

    public async Task<InvoiceDto?> GetInvoiceByNumberAsync(
        string invoiceNumber,
        CancellationToken cancellationToken)
    {
        var invoice = await _db.LocalInvoices
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.InvoiceNumber == invoiceNumber, cancellationToken);

        return invoice is null ? null : ToInvoice(invoice);
    }

    public async Task<InvoiceDto?> GetInvoiceByReceiptIdAsync(
        string localReceiptId,
        CancellationToken cancellationToken)
    {
        var invoice = await _db.LocalInvoices
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.LocalReceiptId == localReceiptId, cancellationToken);

        return invoice is null ? null : ToInvoice(invoice);
    }

    public async Task<IReadOnlyCollection<InvoiceDto>> GetInvoicesByShiftIdAsync(
        string shiftId,
        CancellationToken cancellationToken)
    {
        return await _db.LocalInvoices
            .AsNoTracking()
            .Where(x => x.ShiftId == shiftId)
            .OrderBy(x => x.CreatedAt)
            .Select(x => ToInvoice(x))
            .ToListAsync(cancellationToken);
    }

    public async Task<InvoiceDto> MarkInvoicePrintedAsync(
        string invoiceNumber,
        CancellationToken cancellationToken)
    {
        var invoice = await _db.LocalInvoices
            .FirstOrDefaultAsync(x => x.InvoiceNumber == invoiceNumber, cancellationToken)
            ?? throw new InvalidOperationException("Накладная не найдена");

        invoice.Status = "Printed";
        invoice.PrintedAt ??= DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        return ToInvoice(invoice);
    }

    public async Task<LocalEmailReceiptLogDto> AddEmailReceiptLogAsync(
        LocalEmailReceiptLogDto log,
        CancellationToken cancellationToken)
    {
        var entity = new LocalEmailReceiptLogEntity
        {
            LocalReceiptId = log.LocalReceiptId,
            CustomerEmail = log.CustomerEmail,
            DocumentType = log.DocumentType,
            AttachmentFileName = log.AttachmentFileName,
            MessageId = log.MessageId,
            Status = log.Status,
            ErrorMessage = log.ErrorMessage,
            CreatedAt = log.CreatedAt,
            SentAt = log.SentAt
        };

        _db.LocalEmailReceiptLogs.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return ToEmailReceiptLog(entity);
    }

    public async Task<IReadOnlyCollection<LocalEmailReceiptLogDto>> GetEmailReceiptLogsByReceiptAsync(
        string localReceiptId,
        CancellationToken cancellationToken)
    {
        return await _db.LocalEmailReceiptLogs
            .AsNoTracking()
            .Where(x => x.LocalReceiptId == localReceiptId)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => ToEmailReceiptLog(x))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<LocalEmailReceiptLogDto>> GetEmailReceiptLogsByShiftAsync(
        string shiftId,
        CancellationToken cancellationToken)
    {
        var receiptIds = await _db.LocalReceipts
            .AsNoTracking()
            .Where(x => x.ShiftId == shiftId)
            .Select(x => x.LocalReceiptId)
            .ToListAsync(cancellationToken);

        return await _db.LocalEmailReceiptLogs
            .AsNoTracking()
            .Where(x => receiptIds.Contains(x.LocalReceiptId))
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => ToEmailReceiptLog(x))
            .ToListAsync(cancellationToken);
    }

    public async Task AddOperationLogAsync(
        AdminOperationLogDto operationLog,
        CancellationToken cancellationToken)
    {
        _db.CashOperationLogs.Add(new CashOperationLogEntity
        {
            OperationId = operationLog.OperationId,
            ShiftId = operationLog.ShiftId,
            LocalReceiptId = operationLog.LocalReceiptId,
            OperationType = operationLog.OperationType,
            ActorLogin = operationLog.ActorLogin,
            ActorName = operationLog.ActorName,
            ActorRole = operationLog.ActorRole,
            WorkstationCode = operationLog.WorkstationCode,
            Description = operationLog.Description,
            DetailsJson = operationLog.DetailsJson,
            CreatedAt = operationLog.CreatedAt
        });

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<AdminShiftDto>> GetShiftsAsync(
        AdminShiftFilter filter,
        CancellationToken cancellationToken)
    {
        var query = ApplyShiftFilter(_db.CashShifts.AsNoTracking(), filter);

        return await query
            .OrderByDescending(x => x.OpenedAt)
            .Select(x => ToAdminShift(x))
            .ToListAsync(cancellationToken);
    }

    public async Task<AdminShiftDetailsDto?> GetShiftDetailsAsync(
        string shiftId,
        CancellationToken cancellationToken)
    {
        var shift = await _db.CashShifts
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.ShiftId == shiftId, cancellationToken);

        if (shift is null)
        {
            return null;
        }

        var receipts = await GetReceiptsByShiftAsync(shiftId, cancellationToken);
        var payments = receipts
            .Where(x => x.PaidAmount > 0)
            .Select(x => new AdminPaymentDto(
                x.LocalReceiptId,
                x.PaymentType,
                x.PaidAmount,
                x.UpdatedAt))
            .ToList();

        var invoices = await GetInvoicesByShiftIdAsync(shiftId, cancellationToken);
        var receiptIds = receipts.Select(x => x.LocalReceiptId).ToList();
        var syncFailedCount = await _db.SyncQueue.CountAsync(
            x => receiptIds.Contains(x.LocalReceiptId) && x.Status == "Failed",
            cancellationToken);

        var operations = await _db.CashOperationLogs
            .AsNoTracking()
            .Where(x => x.ShiftId == shiftId)
            .OrderByDescending(x => x.CreatedAt)
            .Take(20)
            .Select(x => ToOperationLog(x))
            .ToListAsync(cancellationToken);

        return new AdminShiftDetailsDto(
            ToAdminShift(shift),
            receipts,
            payments,
            invoices,
            syncFailedCount,
            operations);
    }

    public async Task<IReadOnlyCollection<AdminReceiptDto>> GetAdminReceiptsAsync(
        AdminReceiptFilter filter,
        CancellationToken cancellationToken)
    {
        var query = _db.LocalReceipts.AsNoTracking().AsQueryable();

        if (filter.DateFrom is not null)
        {
            query = query.Where(x => x.CreatedAt >= filter.DateFrom.Value);
        }

        if (filter.DateTo is not null)
        {
            query = query.Where(x => x.CreatedAt <= filter.DateTo.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.CashierLogin))
        {
            query = query.Where(x => x.CashierLogin == filter.CashierLogin);
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            query = query.Where(x => x.Status == filter.Status);
        }

        return await query
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => ToAdminReceipt(x))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<AdminReceiptDto>> GetReceiptsByShiftAsync(
        string shiftId,
        CancellationToken cancellationToken)
    {
        return await _db.LocalReceipts
            .AsNoTracking()
            .Where(x => x.ShiftId == shiftId)
            .OrderBy(x => x.CreatedAt)
            .Select(x => ToAdminReceipt(x))
            .ToListAsync(cancellationToken);
    }

    public async Task<AdminReceiptDetailsDto?> GetReceiptDetailsAsync(
        string localReceiptId,
        CancellationToken cancellationToken)
    {
        var receipt = await GetReceiptAsync(localReceiptId, null, cancellationToken);
        if (receipt is null)
        {
            return null;
        }

        var invoice = await GetInvoiceByReceiptIdAsync(localReceiptId, cancellationToken);
        var syncQueue = await _db.SyncQueue
            .AsNoTracking()
            .Where(x => x.LocalReceiptId == localReceiptId)
            .OrderBy(x => x.CreatedAt)
            .Select(x => new SyncQueueItemDto(
                x.Id,
                x.LocalReceiptId,
                x.OperationType,
                x.PayloadJson,
                x.Status,
                x.TryCount,
                x.LastError,
                x.CreatedAt,
                x.LastTryAt,
                x.CompletedAt))
            .ToListAsync(cancellationToken);

        var operations = await _db.CashOperationLogs
            .AsNoTracking()
            .Where(x => x.LocalReceiptId == localReceiptId)
            .OrderBy(x => x.CreatedAt)
            .Select(x => ToOperationLog(x))
            .ToListAsync(cancellationToken);

        return new AdminReceiptDetailsDto(receipt, invoice, syncQueue, operations);
    }

    public async Task<IReadOnlyCollection<AdminOperationLogDto>> GetOperationLogsAsync(
        AdminOperationFilter filter,
        CancellationToken cancellationToken)
    {
        var query = _db.CashOperationLogs.AsNoTracking().AsQueryable();

        if (filter.DateFrom is not null)
        {
            query = query.Where(x => x.CreatedAt >= filter.DateFrom.Value);
        }

        if (filter.DateTo is not null)
        {
            query = query.Where(x => x.CreatedAt <= filter.DateTo.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.OperationType))
        {
            query = query.Where(x => x.OperationType == filter.OperationType);
        }

        if (!string.IsNullOrWhiteSpace(filter.CashierLogin))
        {
            query = query.Where(x => x.ActorLogin == filter.CashierLogin);
        }

        if (!string.IsNullOrWhiteSpace(filter.LocalReceiptId))
        {
            query = query.Where(x => x.LocalReceiptId == filter.LocalReceiptId);
        }

        if (!string.IsNullOrWhiteSpace(filter.ShiftId))
        {
            query = query.Where(x => x.ShiftId == filter.ShiftId);
        }

        return await query
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => ToOperationLog(x))
            .ToListAsync(cancellationToken);
    }

    public async Task<AdminSummaryDto> GetAdminSummaryAsync(
        DateTime? dateFrom,
        DateTime? dateTo,
        CancellationToken cancellationToken)
    {
        var shiftsQuery = ApplyPeriod(_db.CashShifts.AsNoTracking(), x => x.OpenedAt, dateFrom, dateTo);
        var receiptsQuery = ApplyPeriod(_db.LocalReceipts.AsNoTracking(), x => x.CreatedAt, dateFrom, dateTo);
        var invoicesQuery = ApplyPeriod(_db.LocalInvoices.AsNoTracking(), x => x.CreatedAt, dateFrom, dateTo);
        var syncQueueQuery = ApplyPeriod(_db.SyncQueue.AsNoTracking(), x => x.CreatedAt, dateFrom, dateTo);
        var operationsQuery = ApplyPeriod(_db.CashOperationLogs.AsNoTracking(), x => x.CreatedAt, dateFrom, dateTo);

        var receiptAmounts = await receiptsQuery
            .Where(x => x.Status == "Confirmed"
                || x.Status == "Fiscalized"
                || x.Status == "Synced"
                || x.Status == "CompletedOffline"
                || (x.Status == "Paid" && x.SyncStatus == "Synced"))
            .Select(x => x.FinalAmount)
            .ToListAsync(cancellationToken);

        return new AdminSummaryDto(
            await shiftsQuery.CountAsync(cancellationToken),
            await shiftsQuery.CountAsync(x => x.Status == "Open", cancellationToken),
            await shiftsQuery.CountAsync(x => x.Status == "Closed", cancellationToken),
            await receiptsQuery.CountAsync(
                x => x.Status == "Confirmed"
                    || x.Status == "Fiscalized"
                    || x.Status == "Synced"
                    || x.Status == "CompletedOffline"
                    || (x.Status == "Paid" && x.SyncStatus == "Synced"),
                cancellationToken),
            receiptAmounts.Sum(),
            await receiptsQuery.CountAsync(x => x.FiscalStatus == "Fiscalized", cancellationToken),
            await invoicesQuery.CountAsync(cancellationToken),
            await syncQueueQuery.CountAsync(x => x.Status == "Pending" || x.Status == "Processing", cancellationToken),
            await syncQueueQuery.CountAsync(x => x.Status == "Failed", cancellationToken),
            await operationsQuery.CountAsync(cancellationToken));
    }

    private async Task UpdateReceiptSyncStateAsync(
        string localReceiptId,
        string? receiptStatus,
        string syncStatus,
        string? lastError,
        int tryCount,
        CancellationToken cancellationToken,
        DateTime? syncedAt = null)
    {
        var receipt = await _db.LocalReceipts.FirstOrDefaultAsync(
            x => x.LocalReceiptId == localReceiptId,
            cancellationToken);

        if (receipt is null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(receiptStatus))
        {
            receipt.Status = receiptStatus;
        }

        receipt.SyncStatus = syncStatus;
        receipt.LastSyncError = lastError;
        receipt.SyncTryCount = tryCount;
        receipt.SyncedAt = syncedAt ?? receipt.SyncedAt;
        receipt.UpdatedAt = DateTime.UtcNow;
    }

    private async Task<LocalReceiptEntity> GetRequiredReceiptEntityAsync(string localReceiptId, CancellationToken cancellationToken)
    {
        return await _db.LocalReceipts
            .Include(x => x.Items)
            .Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.LocalReceiptId == localReceiptId, cancellationToken)
            ?? throw new InvalidOperationException("Чек не найден");
    }

    private static void EnsureDraftStatus(LocalReceiptEntity receipt, string message)
    {
        if (receipt.Status != "Draft")
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void RecalculateDraftTotals(LocalReceiptEntity receipt)
    {
        var total = receipt.Items.Sum(x => x.LineTotal);
        receipt.InitialAmount = total;
        receipt.FinalAmount = total;
        receipt.UpdatedAt = DateTime.UtcNow;
    }

    private async Task RecalculateShiftTotalsAsync(string shiftId, CancellationToken cancellationToken)
    {
        var shift = await _db.CashShifts.FirstOrDefaultAsync(x => x.ShiftId == shiftId, cancellationToken);
        if (shift is null)
        {
            return;
        }

        shift.TotalReceipts = await _db.LocalReceipts.CountAsync(x =>
            x.ShiftId == shiftId
            && (x.Status == "Confirmed"
                || x.Status == "Fiscalized"
                || x.Status == "Synced"
                || x.Status == "CompletedOffline"
                || (x.Status == "Paid" && x.SyncStatus == "Synced")),
            cancellationToken);

        var receiptAmounts = await _db.LocalReceipts
            .Where(x => x.ShiftId == shiftId
                && (x.Status == "Confirmed"
                    || x.Status == "Fiscalized"
                    || x.Status == "Synced"
                    || x.Status == "CompletedOffline"
                    || (x.Status == "Paid" && x.SyncStatus == "Synced")))
            .Select(x => x.FinalAmount)
            .ToListAsync(cancellationToken);

        shift.TotalAmount = receiptAmounts.Sum();
    }

    private static CashShift ToShift(CashShiftEntity entity)
    {
        return new CashShift
        {
            ShiftId = entity.ShiftId,
            CashierLogin = entity.CashierLogin,
            CashierName = entity.CashierName,
            WorkstationCode = entity.WorkstationCode,
            OpenedAt = entity.OpenedAt,
            ClosedAt = entity.ClosedAt,
            Status = entity.Status,
            TotalReceipts = entity.TotalReceipts,
            TotalAmount = entity.TotalAmount
        };
    }

    private static LocalReceipt ToReceipt(LocalReceiptEntity entity)
    {
        return new LocalReceipt
        {
            LocalReceiptId = entity.LocalReceiptId,
            ShiftId = entity.ShiftId,
            CashierLogin = entity.CashierLogin,
            CashierName = entity.CashierName,
            WorkstationCode = entity.WorkstationCode,
            ErpReceiptId = entity.ErpReceiptId,
            Status = entity.Status,
            CustomerPhone = entity.CustomerPhone,
            InitialAmount = entity.InitialAmount,
            FinalAmount = entity.FinalAmount,
            RequestedBonuses = entity.RequestedBonuses,
            PaidAmount = entity.PaidAmount,
            PaymentType = entity.PaymentType,
            Payments = entity.Payments
                .OrderBy(x => x.PaidAt)
                .ThenBy(x => x.Id)
                .Select(ToPayment)
                .ToList(),
            CreatedAt = entity.CreatedAt,
            UpdatedAt = entity.UpdatedAt,
            FiscalStatus = entity.FiscalStatus,
            FiscalNumber = entity.FiscalNumber,
            FiscalDocumentNumber = entity.FiscalDocumentNumber,
            FiscalSign = entity.FiscalSign,
            FiscalizedAt = entity.FiscalizedAt,
            FiscalErrorMessage = entity.FiscalErrorMessage,
            CorrelationId = entity.CorrelationId,
            LastReceiptEventMessageId = entity.LastReceiptEventMessageId,
            SyncStatus = entity.SyncStatus,
            LastSyncError = entity.LastSyncError,
            SyncedAt = entity.SyncedAt,
            SyncTryCount = entity.SyncTryCount,
            IsOfflineCreated = entity.IsOfflineCreated,
            Items = entity.Items
                .OrderBy(x => x.Id)
                .Select(ToItem)
                .ToList()
        };
    }

    private static LocalReceiptHistoryItem ToHistoryItem(LocalReceiptEntity entity)
    {
        return new LocalReceiptHistoryItem(
            entity.LocalReceiptId,
            entity.ErpReceiptId,
            entity.Status,
            entity.CustomerPhone,
            entity.InitialAmount,
            entity.FinalAmount,
            entity.PaidAmount,
            entity.PaymentType,
            entity.CreatedAt,
            entity.UpdatedAt,
            entity.Items.OrderBy(x => x.Id).Select(ToItem).ToList());
    }

    private static CashItemRequest ToItem(LocalReceiptItemEntity entity)
    {
        return new CashItemRequest(
            entity.ProductId,
            entity.Quantity,
            entity.Price,
            entity.ProductName,
            entity.Barcode);
    }

    private static LocalReceiptPaymentDto ToPayment(LocalReceiptPaymentEntity entity)
    {
        return new LocalReceiptPaymentDto(
            entity.Id,
            entity.LocalReceiptId,
            entity.PaymentType,
            entity.CertificateCode,
            entity.Amount,
            entity.ReceivedAmount,
            entity.ChangeAmount,
            entity.BurnedAmount,
            entity.ExternalProvider,
            entity.ExternalPaymentId,
            entity.PaidAt);
    }

    private static ExternalPaymentDto ToExternalPayment(ExternalPaymentEntity entity)
    {
        return new ExternalPaymentDto(
            entity.Id,
            entity.LocalReceiptId,
            entity.Provider,
            entity.ProviderPaymentId,
            entity.ProviderPaymentIntentId,
            entity.Status,
            entity.Amount,
            entity.Currency,
            entity.ConfirmationUrl,
            entity.CreatedAt,
            entity.UpdatedAt,
            entity.PaidAt,
            entity.LastError);
    }

    private static InvoiceDto ToInvoice(LocalInvoiceEntity entity)
    {
        return new InvoiceDto
        {
            Id = entity.Id,
            InvoiceNumber = entity.InvoiceNumber,
            LocalReceiptId = entity.LocalReceiptId,
            ErpReceiptId = entity.ErpReceiptId,
            ShiftId = entity.ShiftId,
            CustomerPhone = entity.CustomerPhone,
            CashierName = entity.CashierName,
            WorkstationCode = entity.WorkstationCode,
            TotalAmount = entity.TotalAmount,
            CreatedAt = entity.CreatedAt,
            PrintedAt = entity.PrintedAt,
            Status = entity.Status,
            InvoiceText = entity.InvoiceText
        };
    }

    private static LocalEmailReceiptLogDto ToEmailReceiptLog(LocalEmailReceiptLogEntity entity)
    {
        return new LocalEmailReceiptLogDto(
            entity.Id,
            entity.LocalReceiptId,
            entity.CustomerEmail,
            entity.DocumentType,
            entity.AttachmentFileName,
            entity.MessageId,
            entity.Status,
            entity.ErrorMessage,
            entity.CreatedAt,
            entity.SentAt);
    }

    private static AdminShiftDto ToAdminShift(CashShiftEntity entity)
    {
        return new AdminShiftDto(
            entity.ShiftId,
            entity.CashierLogin,
            entity.CashierName,
            entity.WorkstationCode,
            entity.OpenedAt,
            entity.ClosedAt,
            entity.Status,
            entity.TotalReceipts,
            entity.TotalAmount);
    }

    private static AdminReceiptDto ToAdminReceipt(LocalReceiptEntity entity)
    {
        return new AdminReceiptDto(
            entity.LocalReceiptId,
            entity.ErpReceiptId,
            entity.Status,
            entity.SyncStatus,
            entity.InitialAmount,
            entity.FinalAmount,
            entity.PaidAmount,
            entity.PaymentType,
            entity.FiscalStatus,
            entity.CreatedAt,
            entity.UpdatedAt);
    }

    private static AdminOperationLogDto ToOperationLog(CashOperationLogEntity entity)
    {
        return new AdminOperationLogDto(
            entity.Id,
            entity.OperationId,
            entity.ShiftId,
            entity.LocalReceiptId,
            entity.OperationType,
            entity.ActorLogin,
            entity.ActorName,
            entity.ActorRole,
            entity.WorkstationCode,
            entity.Description,
            entity.DetailsJson,
            entity.CreatedAt);
    }

    private static IQueryable<CashShiftEntity> ApplyShiftFilter(
        IQueryable<CashShiftEntity> query,
        AdminShiftFilter filter)
    {
        if (filter.DateFrom is not null)
        {
            query = query.Where(x => x.OpenedAt >= filter.DateFrom.Value);
        }

        if (filter.DateTo is not null)
        {
            query = query.Where(x => x.OpenedAt <= filter.DateTo.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.CashierLogin))
        {
            query = query.Where(x => x.CashierLogin == filter.CashierLogin);
        }

        if (!string.IsNullOrWhiteSpace(filter.Status))
        {
            query = query.Where(x => x.Status == filter.Status);
        }

        return query;
    }

    private static IQueryable<T> ApplyPeriod<T>(
        IQueryable<T> query,
        Expression<Func<T, DateTime>> dateSelector,
        DateTime? dateFrom,
        DateTime? dateTo)
    {
        if (dateFrom is not null)
        {
            query = query.Where(BuildDatePredicate(dateSelector, dateFrom.Value, greaterOrEqual: true));
        }

        if (dateTo is not null)
        {
            query = query.Where(BuildDatePredicate(dateSelector, dateTo.Value, greaterOrEqual: false));
        }

        return query;
    }

    private static Expression<Func<T, bool>> BuildDatePredicate<T>(
        Expression<Func<T, DateTime>> dateSelector,
        DateTime value,
        bool greaterOrEqual)
    {
        var body = greaterOrEqual
            ? Expression.GreaterThanOrEqual(dateSelector.Body, Expression.Constant(value))
            : Expression.LessThanOrEqual(dateSelector.Body, Expression.Constant(value));

        return Expression.Lambda<Func<T, bool>>(body, dateSelector.Parameters);
    }
}
