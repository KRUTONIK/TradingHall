using System.Security.Claims;
using System.Text.Json;
using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Common.Exceptions;
using TradingHallERP.Application.Models;
using TradingHallERP.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace TradingHallERP.Application.Services;

public sealed class SalesWorkflowService
{
    private const string CommandExchange = "erp.loyalty.commands";
    private const string CashDeskReceiptExchange = "erp.cashdesk.receipts";
    private const string DesktopReceiptExchange = "erp.desktop.receipts";
    private const string DesktopReceiptMessageType = "DesktopReceiptMessage";
    private static readonly JsonSerializerOptions MessageJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IErpDbContext _dbContext;
    private readonly IMessagePublisher _messagePublisher;
    private readonly IRequestCoordinator _requestCoordinator;
    private readonly GiftCertificateService _giftCertificateService;
    private readonly ILogger<SalesWorkflowService> _logger;

    public SalesWorkflowService(
        IErpDbContext dbContext,
        IMessagePublisher messagePublisher,
        IRequestCoordinator requestCoordinator,
        ILogger<SalesWorkflowService>? logger = null,
        GiftCertificateService? giftCertificateService = null)
    {
        _dbContext = dbContext;
        _messagePublisher = messagePublisher;
        _requestCoordinator = requestCoordinator;
        _giftCertificateService = giftCertificateService
            ?? new GiftCertificateService(dbContext, NullLogger<GiftCertificateService>.Instance);
        _logger = logger ?? NullLogger<SalesWorkflowService>.Instance;
    }

    public async Task<CalculateReceiptResult> CalculateAsync(
        CalculateReceiptRequest request,
        ClaimsPrincipal user,
        CancellationToken cancellationToken)
    {
        ValidateCalculate(request);

        var workstation = await _dbContext.Workstations
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.WorkstationCode == request.WorkstationCode, cancellationToken);

        if (workstation is null || !workstation.LoyaltyAttached || !workstation.CashdeskAttached)
        {
            throw new ConflictException("workstation_not_ready", "Касса не связана с модулем лояльности.");
        }

        var productMap = await _dbContext.Products
            .Where(x => request.Items.Select(i => i.ProductId).Contains(x.Id) && !x.IsDeleted)
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        if (productMap.Count != request.Items.Select(x => x.ProductId).Distinct().Count())
        {
            throw new ValidationExceptionEx("Один или несколько товаров не найдены.");
        }

        var receipt = new Receipt
        {
            Status = "CalculationRequested",
            DeviceCode = request.DeviceCode,
            InitialAmount = request.InitialAmount,
            FinalAmount = request.InitialAmount,
            RequestedBonuses = request.RequestedBonuses,
            CustomerPhoneSnapshot = request.CustomerPhone,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Items = request.Items.Select(x => new ReceiptItem
            {
                ProductId = x.ProductId,
                Quantity = x.Quantity,
                Price = x.Price
            }).ToList()
        };

        _dbContext.Receipts.Add(receipt);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var cashierIdClaim = user.FindFirst("cashier_id")?.Value;
        if (!int.TryParse(cashierIdClaim, out var cashierId))
        {
            throw new UnauthorizedExceptionEx("cashier_claim_missing", "JWT не содержит cashier_id.");
        }

        var correlationId = string.IsNullOrWhiteSpace(request.CorrelationId)
            ? $"receipt-{receipt.Id}-calculate"
            : request.CorrelationId.Trim();
        _dbContext.ReceiptWorkflowStates.Add(new ReceiptWorkflowState
        {
            ReceiptId = receipt.Id,
            State = "CalculationRequested",
            CorrelationId = correlationId,
            WorkstationCode = request.WorkstationCode,
            UpdatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        var command = new LoyaltyCalculateCommand(
            receipt.Id,
            cashierId,
            request.DeviceCode,
            request.CustomerPhone,
            request.InitialAmount,
            request.CouponCode,
            request.RequestedBonuses,
            request.WorkstationCode,
            request.Items.Select(x => new SaleItemDto(x.ProductId, x.Quantity, x.Price, productMap[x.ProductId].CategoryId)).ToList());

        try
        {
            _logger.LogInformation(
                "Публикуем событие для Loyalty: exchange={Exchange}, routingKey={RoutingKey}, messageType={MessageType}, correlationId={CorrelationId}, receiptId={ReceiptId}, status={Status}",
                CommandExchange,
                "loyalty.commands",
                "CalculateLoyaltyCommand",
                correlationId,
                receipt.Id,
                receipt.Status);

            await _messagePublisher.PublishAsync(
                CommandExchange,
                "loyalty.commands",
                "CalculateLoyaltyCommand",
                correlationId,
                request.WorkstationCode,
                JsonSerializer.Serialize(command),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not AppException)
        {
            var errorMessage = $"Не получилось отправить чек в desktop-очередь лояльности: {ex.Message}";
            await SetWorkflowErrorAsync(
                receipt.Id,
                correlationId,
                "PublishFailed",
                errorMessage,
                cancellationToken);

            throw new IntegrationException(
                "loyalty_publish_failed",
                "Не удалось рассчитать чек",
                502,
                BuildWorkflowDetails(receipt.Id, correlationId, "PublishFailed", errorMessage));
        }

        try
        {
            return await _requestCoordinator.WaitAsync<CalculateReceiptResult>(correlationId, TimeSpan.FromSeconds(15), cancellationToken);
        }
        catch (IntegrationException ex)
        {
            var workflow = await GetWorkflowStateAsync(receipt.Id, cancellationToken);
            var lastError = string.IsNullOrWhiteSpace(workflow?.LastError)
                ? ex.Message
                : workflow.LastError;

            if (workflow is null || string.IsNullOrWhiteSpace(workflow.LastError))
            {
                await SetWorkflowErrorAsync(
                    receipt.Id,
                    correlationId,
                    workflow?.State ?? "Failed",
                    lastError,
                    cancellationToken);
                workflow = await GetWorkflowStateAsync(receipt.Id, cancellationToken);
            }

            throw new IntegrationException(
                ex.Code,
                "Не удалось рассчитать чек",
                ex.StatusCode,
                BuildWorkflowDetails(
                    receipt.Id,
                    correlationId,
                    workflow?.State ?? "Failed",
                    lastError));
        }
        catch (TimeoutException)
        {
            const string timeoutMessage = "Модуль лояльности не ответил за 15 секунд.";
            await SetTimeoutAsync(receipt.Id, correlationId, timeoutMessage, cancellationToken);
            throw new IntegrationException(
                "loyalty_timeout",
                "Не удалось рассчитать чек",
                504,
                BuildWorkflowDetails(receipt.Id, correlationId, "LoyaltyTimeout", timeoutMessage));
        }
    }

    public async Task<CalculateReceiptResult> SubmitCashDeskReceiptAsync(
        SubmitCashDeskReceiptRequest request,
        ClaimsPrincipal user,
        CancellationToken cancellationToken)
    {
        ValidateCashDeskSubmit(request);

        var workstation = await _dbContext.Workstations
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.WorkstationCode == request.WorkstationCode, cancellationToken);

        if (workstation is null || !workstation.CashdeskAttached)
        {
            throw new ConflictException("workstation_not_ready", "Рабочее место кассы ещё не привязано.");
        }

        var productMap = await _dbContext.Products
            .Where(x => request.Items.Select(i => i.ProductId).Contains(x.Id) && !x.IsDeleted)
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        if (productMap.Count != request.Items.Select(x => x.ProductId).Distinct().Count())
        {
            throw new ValidationExceptionEx("Один или несколько товаров не найдены.");
        }

        var now = DateTime.UtcNow;
        var receipt = new Receipt
        {
            Status = "CalculationRequested",
            DeviceCode = request.DeviceCode,
            InitialAmount = request.InitialAmount,
            FinalAmount = request.InitialAmount,
            RequestedBonuses = 0m,
            CustomerPhoneSnapshot = null,
            CreatedAt = now,
            UpdatedAt = now,
            Items = request.Items.Select(x => new ReceiptItem
            {
                ProductId = x.ProductId,
                Quantity = x.Quantity,
                Price = x.Price
            }).ToList()
        };

        _dbContext.Receipts.Add(receipt);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var correlationId = string.IsNullOrWhiteSpace(request.CorrelationId)
            ? $"receipt-{receipt.Id}-cashdesk"
            : request.CorrelationId.Trim();

        _logger.LogInformation(
            "Чек создан в ERP: receiptId={ReceiptId}, correlationId={CorrelationId}, workstationCode={WorkstationCode}, initialAmount={InitialAmount}, itemsCount={ItemsCount}, status={Status}",
            receipt.Id,
            correlationId,
            request.WorkstationCode,
            receipt.InitialAmount,
            request.Items.Count,
            receipt.Status);

        _dbContext.ReceiptWorkflowStates.Add(new ReceiptWorkflowState
        {
            ReceiptId = receipt.Id,
            State = "WaitingForLoyalty",
            CorrelationId = correlationId,
            WorkstationCode = request.WorkstationCode,
            LastError = null,
            UpdatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        var desktopMessage = new DesktopReceiptMessage(
            receipt.Id,
            request.LocalReceiptId,
            correlationId,
            request.DeviceCode,
            request.WorkstationCode,
            request.InitialAmount,
            request.Items
                .Select(x => new DesktopReceiptItemDto(
                    x.ProductId,
                    x.Quantity,
                    x.Price,
                    productMap[x.ProductId].CategoryId,
                    productMap[x.ProductId].Name,
                    null))
                .ToList(),
            now);

        try
        {
            _logger.LogInformation(
                "Публикуем чек в desktop-очередь лояльности: exchange={Exchange}, routingKey={RoutingKey}, messageType={MessageType}, correlationId={CorrelationId}, receiptId={ReceiptId}, workstationCode={WorkstationCode}, itemsCount={ItemsCount}, initialAmount={InitialAmount}",
                DesktopReceiptExchange,
                $"desktop.{request.WorkstationCode}",
                DesktopReceiptMessageType,
                correlationId,
                receipt.Id,
                request.WorkstationCode,
                desktopMessage.Items.Count,
                desktopMessage.InitialAmount);

            await _messagePublisher.PublishAsync(
                DesktopReceiptExchange,
                $"desktop.{request.WorkstationCode}",
                DesktopReceiptMessageType,
                correlationId,
                request.WorkstationCode,
                JsonSerializer.Serialize(desktopMessage, MessageJsonOptions),
                cancellationToken);

            _logger.LogInformation(
                "Чек опубликован в desktop-очередь лояльности: exchange={Exchange}, routingKey={RoutingKey}, messageType={MessageType}, correlationId={CorrelationId}, receiptId={ReceiptId}, state={State}",
                DesktopReceiptExchange,
                $"desktop.{request.WorkstationCode}",
                DesktopReceiptMessageType,
                correlationId,
                receipt.Id,
                "WaitingForLoyalty");
        }
        catch (Exception ex) when (ex is not AppException)
        {
            var errorMessage = $"Не получилось отправить чек в модуль лояльности: {ex.Message}";
            await SetWorkflowErrorAsync(
                receipt.Id,
                correlationId,
                "PublishFailed",
                errorMessage,
                cancellationToken);

            throw new IntegrationException(
                "loyalty_publish_failed",
                "Не удалось отправить чек в ERP",
                502,
                BuildWorkflowDetails(receipt.Id, correlationId, "PublishFailed", errorMessage));
        }

        var result = new CalculateReceiptResult(
            receipt.Id,
            "WaitingForLoyalty",
            receipt.FinalAmount,
            0m,
            0m,
            0m,
            new TerminalInfoDto(
                null,
                null,
                0m,
                "Чек отправлен в ERP, ждём обработку лояльности"),
            null,
            Array.Empty<int>());

        return result;
    }

    public async Task<WorkflowResult> ImportOfflineCashDeskReceiptAsync(
        ImportOfflineCashDeskReceiptRequest request,
        CancellationToken cancellationToken)
    {
        LogOfflineImportRequest(request);
        ValidateOfflineImportRequest(request);

        var workstation = await _dbContext.Workstations
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.WorkstationCode == request.WorkstationCode, cancellationToken);

        if (workstation is null || !workstation.CashdeskAttached)
        {
            throw new ConflictException("workstation_not_ready", "Рабочее место кассы ещё не привязано.");
        }

        var existing = await FindExistingOfflineReceiptAsync(request, cancellationToken);
        if (existing is not null)
        {
            return new WorkflowResult
            {
                ReceiptId = existing.Id,
                Status = "ImportedOffline",
                Message = "Offline-чек уже импортирован"
            };
        }

        var resolvedItems = await ResolveOfflineImportItemsAsync(request.Items, cancellationToken);
        ValidateOfflineImportAmounts(request, resolvedItems);
        ValidateOfflineImportPayments(request);

        var now = DateTime.UtcNow;
        var finalAmount = request.FinalAmount > 0 ? request.FinalAmount : request.InitialAmount;
        var paidAt = request.PaidAt
            ?? request.Payments?.OrderByDescending(x => x.PaidAt).FirstOrDefault()?.PaidAt
            ?? now;
        var payments = BuildOfflineReceiptPayments(request, paidAt);
        var correlationId = string.IsNullOrWhiteSpace(request.CorrelationId)
            ? $"offline-{request.LocalReceiptId ?? Guid.NewGuid().ToString("N")}"
            : request.CorrelationId.Trim();
        var receipt = new Receipt
        {
            Status = "ImportedOffline",
            DeviceCode = request.DeviceCode,
            InitialAmount = request.InitialAmount,
            FinalAmount = finalAmount,
            RequestedBonuses = 0m,
            CustomerPhoneSnapshot = string.IsNullOrWhiteSpace(request.CustomerPhone) ? null : request.CustomerPhone.Trim(),
            CreatedAt = request.CreatedAt ?? paidAt,
            UpdatedAt = now,
            IsOfflineReceipt = true,
            LoyaltyApplied = false,
            SourceLocalReceiptId = string.IsNullOrWhiteSpace(request.LocalReceiptId) ? null : request.LocalReceiptId.Trim(),
            Items = resolvedItems.Select(x => new ReceiptItem
            {
                ProductId = x.ResolvedProductId,
                Quantity = x.Quantity,
                Price = x.Price
            }).ToList(),
            Payments = payments
        };

        _dbContext.Receipts.Add(receipt);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);

            _dbContext.ReceiptWorkflowStates.Add(new ReceiptWorkflowState
            {
                ReceiptId = receipt.Id,
                State = "ImportedOffline",
                CorrelationId = correlationId,
                WorkstationCode = request.WorkstationCode,
                LastError = null,
                UpdatedAt = DateTime.UtcNow
            });

            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(
                ex,
                "Failed to save offline receipt import: localReceiptId={LocalReceiptId}, workstationCode={WorkstationCode}, correlationId={CorrelationId}",
                request.LocalReceiptId,
                request.WorkstationCode,
                correlationId);
            throw new ValidationExceptionEx(
                "Не удалось сохранить offline-чек в ERP",
                new Dictionary<string, object?> { ["details"] = ex.InnerException?.Message ?? ex.Message });
        }

        return new WorkflowResult
        {
            ReceiptId = receipt.Id,
            Status = "ImportedOffline",
            Message = "Offline-чек импортирован"
        };
    }

    private async Task<WorkflowResult> ImportOfflineCashDeskReceiptLegacyAsync(
        ImportOfflineCashDeskReceiptRequest request,
        CancellationToken cancellationToken)
    {
        ValidateCashDeskSubmit(new SubmitCashDeskReceiptRequest(
            request.DeviceCode,
            request.InitialAmount,
            request.WorkstationCode,
            null,
            request.Items,
            request.LocalReceiptId,
            request.CashierLogin,
            request.CashierName,
            request.ShiftId));

        var workstation = await _dbContext.Workstations
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.WorkstationCode == request.WorkstationCode, cancellationToken);

        if (workstation is null || !workstation.CashdeskAttached)
        {
            throw new ConflictException("workstation_not_ready", "Рабочее место кассы ещё не привязано.");
        }

        if (!string.IsNullOrWhiteSpace(request.LocalReceiptId))
        {
            var existing = await _dbContext.Receipts
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.SourceLocalReceiptId == request.LocalReceiptId, cancellationToken);
            if (existing is not null)
            {
                return new WorkflowResult
                {
                    ReceiptId = existing.Id,
                    Status = "Confirmed",
                    Message = "Offline-чек уже импортирован"
                };
            }
        }

        var productMap = await _dbContext.Products
            .Where(x => request.Items.Select(i => i.ProductId).Contains(x.Id) && !x.IsDeleted)
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        if (productMap.Count != request.Items.Select(x => x.ProductId).Distinct().Count())
        {
            throw new ValidationExceptionEx("Один или несколько товаров не найдены.");
        }

        var now = DateTime.UtcNow;
        var receipt = new Receipt
        {
            Status = "Confirmed",
            DeviceCode = request.DeviceCode,
            InitialAmount = request.InitialAmount,
            FinalAmount = request.FinalAmount > 0 ? request.FinalAmount : request.InitialAmount,
            RequestedBonuses = 0m,
            CustomerPhoneSnapshot = request.CustomerPhone,
            CreatedAt = request.PaidAt ?? now,
            UpdatedAt = now,
            IsOfflineReceipt = request.IsOfflineReceipt,
            LoyaltyApplied = request.LoyaltyApplied,
            SourceLocalReceiptId = request.LocalReceiptId,
            Items = request.Items.Select(x => new ReceiptItem
            {
                ProductId = x.ProductId,
                Quantity = x.Quantity,
                Price = x.Price
            }).ToList()
        };

        _dbContext.Receipts.Add(receipt);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _dbContext.ReceiptWorkflowStates.Add(new ReceiptWorkflowState
        {
            ReceiptId = receipt.Id,
            State = "Confirmed",
            CorrelationId = $"offline-{receipt.Id}",
            WorkstationCode = request.WorkstationCode,
            LastError = null,
            UpdatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        if (request.Payments is { Count: > 0 })
        {
            var confirmRequest = new ConfirmReceiptRequest(
                receipt.Id,
                request.WorkstationCode,
                $"offline-{receipt.Id}",
                request.LocalReceiptId,
                request.PaymentType,
                request.PaidAmount,
                receipt.FinalAmount,
                request.PaidAt,
                request.CashierLogin,
                request.CashierName,
                request.Payments);

            await ValidateGiftCertificatePaymentsAsync(confirmRequest, cancellationToken);
            await RedeemGiftCertificatePaymentsAsync(confirmRequest, receipt.Id, cancellationToken);
        }

        return new WorkflowResult
        {
            ReceiptId = receipt.Id,
            Status = "Confirmed",
            Message = "Offline-чек импортирован"
        };
    }

    private async Task<Receipt?> FindExistingOfflineReceiptAsync(
        ImportOfflineCashDeskReceiptRequest request,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.LocalReceiptId))
        {
            var localReceiptId = request.LocalReceiptId.Trim();
            var existing = await _dbContext.Receipts
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.SourceLocalReceiptId == localReceiptId, cancellationToken);
            if (existing is not null)
            {
                return existing;
            }
        }

        if (string.IsNullOrWhiteSpace(request.CorrelationId))
        {
            return null;
        }

        var correlationId = request.CorrelationId.Trim();
        var workflow = await _dbContext.ReceiptWorkflowStates
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.CorrelationId == correlationId, cancellationToken);
        if (workflow is null)
        {
            return null;
        }

        return await _dbContext.Receipts
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == workflow.ReceiptId, cancellationToken);
    }

    private async Task<IReadOnlyCollection<ResolvedOfflineItem>> ResolveOfflineImportItemsAsync(
        IReadOnlyCollection<SaleItemDto> items,
        CancellationToken cancellationToken)
    {
        var productIds = items
            .Where(x => x.ProductId > 0)
            .Select(x => x.ProductId)
            .Distinct()
            .ToList();
        var barcodes = items
            .Select(x => x.Barcode?.Trim())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList()!;

        var products = await _dbContext.Products
            .AsNoTracking()
            .Where(x => !x.IsDeleted
                && (productIds.Contains(x.Id) || (x.Barcode != null && barcodes.Contains(x.Barcode))))
            .ToListAsync(cancellationToken);
        var productsById = products.ToDictionary(x => x.Id);
        var productsByBarcode = products
            .Where(x => !string.IsNullOrWhiteSpace(x.Barcode))
            .GroupBy(x => x.Barcode!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);

        var resolved = new List<ResolvedOfflineItem>();
        foreach (var item in items)
        {
            Product? product = null;
            if (item.ProductId > 0)
            {
                productsById.TryGetValue(item.ProductId, out product);
            }

            if (product is null && !string.IsNullOrWhiteSpace(item.Barcode))
            {
                productsByBarcode.TryGetValue(item.Barcode.Trim(), out product);
            }

            if (product is null)
            {
                throw new ValidationExceptionEx(
                    $"Товар не найден в ERP при импорте offline-чека: productId={item.ProductId}, barcode={item.Barcode ?? "-"}");
            }

            resolved.Add(new ResolvedOfflineItem(product.Id, item.Quantity, item.Price, item.Barcode, item.ProductName));
        }

        return resolved
            .GroupBy(x => x.ResolvedProductId)
            .Select(group =>
            {
                var prices = group.Select(x => x.Price).Distinct().ToList();
                if (prices.Count > 1)
                {
                    throw new ValidationExceptionEx(
                        $"Для товара productId={group.Key} в offline-чеке переданы разные цены.");
                }

                var first = group.First();
                return first with { Quantity = group.Sum(x => x.Quantity) };
            })
            .ToList();
    }

    private static void ValidateOfflineImportRequest(ImportOfflineCashDeskReceiptRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.DeviceCode))
        {
            throw new ValidationExceptionEx("Код устройства обязателен.");
        }

        if (string.IsNullOrWhiteSpace(request.WorkstationCode))
        {
            throw new ValidationExceptionEx("Код рабочего места обязателен.");
        }

        if (request.Items.Count == 0)
        {
            throw new ValidationExceptionEx("В offline-чеке нет товаров.");
        }

        foreach (var item in request.Items)
        {
            if (item.Quantity <= 0)
            {
                throw new ValidationExceptionEx("Количество товара должно быть больше 0.");
            }

            if (item.Price < 0)
            {
                throw new ValidationExceptionEx("Цена товара не может быть отрицательной.");
            }
        }
    }

    private static void ValidateOfflineImportAmounts(
        ImportOfflineCashDeskReceiptRequest request,
        IReadOnlyCollection<ResolvedOfflineItem> items)
    {
        var initialAmount = Math.Round(request.InitialAmount, 2, MidpointRounding.AwayFromZero);
        var finalAmount = Math.Round(request.FinalAmount > 0 ? request.FinalAmount : request.InitialAmount, 2, MidpointRounding.AwayFromZero);
        var itemsTotal = Math.Round(items.Sum(x => x.Quantity * x.Price), 2, MidpointRounding.AwayFromZero);
        if (finalAmount <= 0)
        {
            throw new ValidationExceptionEx("Итоговая сумма offline-чека должна быть больше 0.");
        }

        if (Math.Abs(itemsTotal - initialAmount) > 0.01m)
        {
            throw new ValidationExceptionEx(
                $"Сумма товаров offline-чека не совпадает с InitialAmount: itemsTotal={itemsTotal}, initialAmount={initialAmount}.");
        }

        if (Math.Abs(initialAmount - finalAmount) > 0.01m)
        {
            throw new ValidationExceptionEx("Offline/no-loyalty чек должен приходить без скидок: FinalAmount должен быть равен InitialAmount.");
        }

        var paymentTotal = Math.Round(request.Payments?.Sum(x => x.Amount) ?? request.PaidAmount ?? 0m, 2, MidpointRounding.AwayFromZero);
        var paidAmount = Math.Round(request.PaidAmount ?? paymentTotal, 2, MidpointRounding.AwayFromZero);
        if (paidAmount + 0.01m < finalAmount)
        {
            throw new ValidationExceptionEx("Offline-чек не оплачен полностью.");
        }

        if (request.Payments is { Count: > 0 } && Math.Abs(paymentTotal - paidAmount) > 0.01m)
        {
            throw new ValidationExceptionEx(
                $"Сумма оплат offline-чека не совпадает с PaidAmount: paymentsTotal={paymentTotal}, paidAmount={paidAmount}.");
        }
    }

    private static void ValidateOfflineImportPayments(ImportOfflineCashDeskReceiptRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.PaymentType))
        {
            ValidateOfflinePaymentType(request.PaymentType);
        }

        foreach (var payment in request.Payments ?? Array.Empty<ConfirmReceiptPaymentDto>())
        {
            ValidateOfflinePaymentType(payment.PaymentType);
            if (payment.Amount <= 0)
            {
                throw new ValidationExceptionEx("Сумма оплаты offline-чека должна быть больше 0.");
            }
        }
    }

    private static void ValidateOfflinePaymentType(string paymentType)
    {
        if (string.Equals(paymentType, "Card", StringComparison.OrdinalIgnoreCase)
            || string.Equals(paymentType, "GiftCertificate", StringComparison.OrdinalIgnoreCase)
            || string.Equals(paymentType, "Cash", StringComparison.OrdinalIgnoreCase)
            || string.Equals(paymentType, "Mixed", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        throw new ValidationExceptionEx($"Неизвестный способ оплаты offline-чека: {paymentType}");
    }

    private static List<ReceiptPayment> BuildOfflineReceiptPayments(
        ImportOfflineCashDeskReceiptRequest request,
        DateTime paidAt)
    {
        if (request.Payments is { Count: > 0 })
        {
            return request.Payments
                .OrderBy(x => x.PaidAt)
                .Select(x => new ReceiptPayment
                {
                    PaymentType = x.PaymentType,
                    Amount = x.Amount,
                    PaidAt = x.PaidAt,
                    CertificateCode = string.IsNullOrWhiteSpace(x.CertificateCode) ? null : x.CertificateCode.Trim(),
                    ExternalProvider = string.IsNullOrWhiteSpace(x.ExternalProvider) ? null : x.ExternalProvider.Trim(),
                    ExternalPaymentId = string.IsNullOrWhiteSpace(x.ExternalPaymentId) ? null : x.ExternalPaymentId.Trim()
                })
                .ToList();
        }

        if (string.IsNullOrWhiteSpace(request.PaymentType) || !request.PaidAmount.HasValue)
        {
            return new List<ReceiptPayment>();
        }

        return new List<ReceiptPayment>
        {
            new()
            {
                PaymentType = request.PaymentType,
                Amount = request.PaidAmount.Value,
                PaidAt = paidAt
            }
        };
    }

    private void LogOfflineImportRequest(ImportOfflineCashDeskReceiptRequest request)
    {
        _logger.LogInformation(
            "Offline receipt import request: localReceiptId={LocalReceiptId}, workstationCode={WorkstationCode}, cashierLogin={CashierLogin}, cashierName={CashierName}, initialAmount={InitialAmount}, finalAmount={FinalAmount}, paidAmount={PaidAmount}, itemsCount={ItemsCount}, paymentsCount={PaymentsCount}, isOfflineReceipt={IsOfflineReceipt}, loyaltyApplied={LoyaltyApplied}, items={Items}, payments={Payments}",
            request.LocalReceiptId,
            request.WorkstationCode,
            request.CashierLogin,
            request.CashierName,
            request.InitialAmount,
            request.FinalAmount,
            request.PaidAmount,
            request.Items.Count,
            request.Payments?.Count ?? 0,
            request.IsOfflineReceipt,
            request.LoyaltyApplied,
            request.Items.Select(x => new
            {
                x.ProductId,
                x.Barcode,
                x.ProductName,
                x.Quantity,
                x.Price,
                LineTotal = x.Quantity * x.Price
            }).ToList(),
            (request.Payments ?? Array.Empty<ConfirmReceiptPaymentDto>()).Select(x => new
            {
                x.PaymentType,
                x.Amount,
                x.CertificateCode,
                x.ExternalProvider
            }).ToList());
    }

    private sealed record ResolvedOfflineItem(
        int ResolvedProductId,
        decimal Quantity,
        decimal Price,
        string? Barcode,
        string? ProductName);

    public async Task<WorkflowResult> ConfirmAsync(ConfirmReceiptRequest request, CancellationToken cancellationToken)
    {
        var receipt = await _dbContext.Receipts.FirstOrDefaultAsync(x => x.Id == request.ReceiptId, cancellationToken);
        if (receipt is null)
        {
            throw new NotFoundException("receipt_not_found", "Чек не найден.");
        }

        await ValidateGiftCertificatePaymentsAsync(request, cancellationToken);

        _logger.LogInformation(
            "Получено подтверждение оплаты: receiptId={ReceiptId}, localReceiptId={LocalReceiptId}, correlationId={CorrelationId}, workstationCode={WorkstationCode}, paymentType={PaymentType}, paidAmount={PaidAmount}, finalAmount={FinalAmount}, cashierLogin={CashierLogin}",
            request.ReceiptId,
            request.LocalReceiptId,
            request.CorrelationId,
            request.WorkstationCode,
            request.PaymentType,
            request.PaidAmount,
            request.FinalAmount,
            request.CashierLogin);

        var correlationId = string.IsNullOrWhiteSpace(request.CorrelationId)
            ? $"receipt-{receipt.Id}-confirm"
            : request.CorrelationId.Trim();
        await UpsertWorkflowAsync(receipt.Id, "ConfirmRequested", correlationId, request.WorkstationCode, cancellationToken);

        _logger.LogInformation(
            "Публикуем подтверждение оплаты для Loyalty: exchange={Exchange}, routingKey={RoutingKey}, messageType={MessageType}, receiptId={ReceiptId}, correlationId={CorrelationId}, workstationCode={WorkstationCode}",
            CommandExchange,
            "loyalty.commands",
            "ConfirmReceiptCommand",
            receipt.Id,
            correlationId,
            request.WorkstationCode);

        await _messagePublisher.PublishAsync(
            CommandExchange,
            "loyalty.commands",
            "ConfirmReceiptCommand",
            correlationId,
            request.WorkstationCode,
            JsonSerializer.Serialize(new LoyaltyConfirmCommand(receipt.Id, request.WorkstationCode)),
            cancellationToken);

        try
        {
            var result = await _requestCoordinator.WaitAsync<WorkflowResult>(correlationId, TimeSpan.FromSeconds(15), cancellationToken);
            if (string.Equals(result.Status, "Confirmed", StringComparison.OrdinalIgnoreCase))
            {
                await RedeemGiftCertificatePaymentsAsync(request, receipt.Id, cancellationToken);
            }

            return result;
        }
        catch (TimeoutException)
        {
            await SetTimeoutAsync(receipt.Id, correlationId, "Подтверждение не завершилось за 15 секунд.", cancellationToken);
            _logger.LogWarning(
                "Loyalty не вернула подтверждение оплаты вовремя: receiptId={ReceiptId}, correlationId={CorrelationId}, workstationCode={WorkstationCode}",
                receipt.Id,
                correlationId,
                request.WorkstationCode);

            throw new IntegrationException("loyalty_timeout", "Подтверждение не завершилось вовремя.", 504);
        }
    }

    private async Task ValidateGiftCertificatePaymentsAsync(
        ConfirmReceiptRequest request,
        CancellationToken cancellationToken)
    {
        var certificatePayments = GetGiftCertificatePayments(request).ToList();
        if (certificatePayments.Count == 0)
        {
            if (string.Equals(request.PaymentType, "GiftCertificate", StringComparison.OrdinalIgnoreCase))
            {
                throw new ValidationExceptionEx("Для оплаты сертификатом передайте код сертификата");
            }

            return;
        }

        if (certificatePayments.Any(x => string.IsNullOrWhiteSpace(x.CertificateCode)))
        {
            throw new ValidationExceptionEx("Введите код сертификата");
        }

        foreach (var payment in GroupGiftCertificatePayments(certificatePayments))
        {
            await _giftCertificateService.ValidateAsync(
                new ValidateGiftCertificateRequest(payment.CertificateCode, payment.Amount),
                cancellationToken);
        }
    }

    private async Task RedeemGiftCertificatePaymentsAsync(
        ConfirmReceiptRequest request,
        int receiptId,
        CancellationToken cancellationToken)
    {
        foreach (var payment in GroupGiftCertificatePayments(GetGiftCertificatePayments(request)))
        {
            await _giftCertificateService.RedeemAsync(
                new RedeemGiftCertificateRequest(
                    payment.CertificateCode,
                    payment.Amount,
                    string.IsNullOrWhiteSpace(request.LocalReceiptId) ? receiptId.ToString() : request.LocalReceiptId),
                cancellationToken);
        }
    }

    private static IEnumerable<ConfirmReceiptPaymentDto> GetGiftCertificatePayments(ConfirmReceiptRequest request)
    {
        return request.Payments?.Where(x =>
            string.Equals(x.PaymentType, "GiftCertificate", StringComparison.OrdinalIgnoreCase)) ?? [];
    }

    private static IEnumerable<(string CertificateCode, decimal Amount)> GroupGiftCertificatePayments(
        IEnumerable<ConfirmReceiptPaymentDto> payments)
    {
        return payments
            .GroupBy(x => x.CertificateCode!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(x => (CertificateCode: x.Key, Amount: x.Sum(payment => payment.Amount)));
    }

    public async Task<WorkflowResult> RollbackAsync(RollbackReceiptRequest request, CancellationToken cancellationToken)
    {
        var receipt = await _dbContext.Receipts.FirstOrDefaultAsync(x => x.Id == request.ReceiptId, cancellationToken);
        if (receipt is null)
        {
            throw new NotFoundException("receipt_not_found", "Чек не найден.");
        }

        var correlationId = string.IsNullOrWhiteSpace(request.CorrelationId)
            ? $"receipt-{receipt.Id}-rollback"
            : request.CorrelationId.Trim();
        await UpsertWorkflowAsync(receipt.Id, "RollbackRequested", correlationId, request.WorkstationCode, cancellationToken);

        await _messagePublisher.PublishAsync(
            CommandExchange,
            "loyalty.commands",
            "RollbackReceiptCommand",
            correlationId,
            request.WorkstationCode,
            JsonSerializer.Serialize(new LoyaltyRollbackCommand(receipt.Id, request.WorkstationCode, request.Reason)),
            cancellationToken);

        try
        {
            return await _requestCoordinator.WaitAsync<WorkflowResult>(correlationId, TimeSpan.FromSeconds(15), cancellationToken);
        }
        catch (TimeoutException)
        {
            await SetTimeoutAsync(receipt.Id, correlationId, "Откат не завершился за 15 секунд.", cancellationToken);
            throw new IntegrationException("loyalty_timeout", "Откат не завершился вовремя.", 504);
        }
    }

    public async Task<ReceiptWorkflowState?> GetWorkflowStateAsync(int receiptId, CancellationToken cancellationToken)
    {
        return await _dbContext.ReceiptWorkflowStates
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.ReceiptId == receiptId, cancellationToken);
    }

    public async Task<ReceiptStatusDto?> GetReceiptAsync(int receiptId, CancellationToken cancellationToken)
    {
        var receipt = await _dbContext.Receipts
            .AsNoTracking()
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.Id == receiptId, cancellationToken);

        if (receipt is null)
        {
            return null;
        }

        return new ReceiptStatusDto(
            receipt.Id,
            receipt.Status,
            receipt.DeviceCode,
            receipt.InitialAmount,
            receipt.FinalAmount,
            receipt.RequestedBonuses,
            receipt.CustomerPhoneSnapshot,
            receipt.TerminalInfoJson,
            receipt.CouponPrintJson,
            receipt.Items.Select(x => new ReceiptItemStatusDto(x.ProductId, x.Quantity, x.Price)).ToList());
    }

    private static void ValidateCalculate(CalculateReceiptRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.WorkstationCode))
        {
            throw new ValidationExceptionEx("workstationCode обязателен.");
        }

        if (request.Items.Count == 0)
        {
            throw new ValidationExceptionEx("Список товаров не может быть пустым.");
        }

        if (request.Items.Any(x => x.Quantity <= 0 || x.Price <= 0))
        {
            throw new ValidationExceptionEx("Количество и цена должны быть положительными.");
        }

        if (request.RequestedBonuses < 0)
        {
            throw new ValidationExceptionEx("requestedBonuses не может быть отрицательным.");
        }
    }

    private static void ValidateCashDeskSubmit(SubmitCashDeskReceiptRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.WorkstationCode))
        {
            throw new ValidationExceptionEx("workstationCode обязателен.");
        }

        if (string.IsNullOrWhiteSpace(request.DeviceCode))
        {
            throw new ValidationExceptionEx("Код устройства обязателен.");
        }

        if (request.Items.Count == 0)
        {
            throw new ValidationExceptionEx("Список товаров не может быть пустым.");
        }

        if (request.Items.Any(x => x.Quantity <= 0 || x.Price <= 0))
        {
            throw new ValidationExceptionEx("Количество и цена должны быть положительными.");
        }

        if (request.InitialAmount <= 0)
        {
            throw new ValidationExceptionEx("Сумма чека должна быть больше нуля.");
        }

        var itemsTotal = request.Items.Sum(x => x.Quantity * x.Price);
        if (Math.Abs(itemsTotal - request.InitialAmount) > 0.01m)
        {
            throw new ValidationExceptionEx("Сумма чека не совпадает с суммой товарных позиций.");
        }
    }

    private async Task UpsertWorkflowAsync(
        int receiptId,
        string state,
        string correlationId,
        string workstationCode,
        CancellationToken cancellationToken)
    {
        var workflow = await _dbContext.ReceiptWorkflowStates
            .FirstOrDefaultAsync(x => x.ReceiptId == receiptId, cancellationToken);

        if (workflow is null)
        {
            workflow = new ReceiptWorkflowState
            {
                ReceiptId = receiptId
            };

            _dbContext.ReceiptWorkflowStates.Add(workflow);
        }

        workflow.State = state;
        workflow.CorrelationId = correlationId;
        workflow.WorkstationCode = workstationCode;
        workflow.LastError = null;
        workflow.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SetTimeoutAsync(
        int receiptId,
        string correlationId,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        await SetWorkflowErrorAsync(receiptId, correlationId, "LoyaltyTimeout", errorMessage, cancellationToken);
    }

    private async Task SetWorkflowErrorAsync(
        int receiptId,
        string correlationId,
        string state,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        var receipt = await _dbContext.Receipts.FirstAsync(x => x.Id == receiptId, cancellationToken);
        receipt.Status = state;
        receipt.UpdatedAt = DateTime.UtcNow;

        var workflow = await _dbContext.ReceiptWorkflowStates.FirstAsync(x => x.ReceiptId == receiptId, cancellationToken);
        workflow.State = state;
        workflow.CorrelationId = correlationId;
        workflow.LastError = errorMessage;
        workflow.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private static Dictionary<string, object?> BuildWorkflowDetails(
        int receiptId,
        string correlationId,
        string state,
        string lastError)
    {
        return new Dictionary<string, object?>
        {
            ["receiptId"] = receiptId,
            ["correlationId"] = correlationId,
            ["state"] = state,
            ["lastError"] = lastError
        };
    }

    private Task PublishCashDeskReceiptUpdatedAsync(
        string messageId,
        string correlationId,
        int receiptId,
        string workstationCode,
        CalculateReceiptResult result,
        string? errorMessage,
        CancellationToken cancellationToken)
    {
        var updateEvent = new CashDeskReceiptUpdatedEvent(
            $"cashdesk-{messageId}",
            correlationId,
            receiptId,
            workstationCode,
            result.Status,
            DateTime.UtcNow,
            result.FinalAmount + result.DiscountAmount + result.SpentBonuses,
            result.FinalAmount,
            result.SpentBonuses,
            result.EarnedBonuses,
            result.DiscountAmount,
            result.TerminalInfo,
            result.CouponPrint,
            result.AppliedOfferIds,
            errorMessage);

        return _messagePublisher.PublishAsync(
            CashDeskReceiptExchange,
            "receipt.updated",
            "CashDeskReceiptUpdatedEvent",
            correlationId,
            workstationCode,
            JsonSerializer.Serialize(updateEvent),
            cancellationToken);
    }
}
