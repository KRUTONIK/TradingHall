using System.Text.Json;
using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Application.Common.Security;
using LoyaltyServer.Application.Common.Validation;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LoyaltyServer.Application.Services;

public sealed class LoyaltyWorkflowService
{
    private const decimal MinimumPayableAmount = 1m;

    private readonly ILoyaltyDbContext _dbContext;
    private readonly IMessagePublisher _messagePublisher;
    private readonly ILoyaltySmsService _smsGateway;
    private readonly ICustomerBalanceLock _balanceLock;

    public LoyaltyWorkflowService(ILoyaltyDbContext dbContext, IMessagePublisher messagePublisher, ILoyaltySmsService smsGateway, ICustomerBalanceLock balanceLock)
    {
        _dbContext = dbContext;
        _messagePublisher = messagePublisher;
        _smsGateway = smsGateway;
        _balanceLock = balanceLock;
    }

    public async Task HandleCalculateAsync(string correlationId, CalculateLoyaltyCommand command, CancellationToken cancellationToken)
    {
        try
        {
            command.EnsureValid();
        }
        catch (Exception ex)
        {
            await PublishFailureAsync(command.ReceiptId, correlationId, command.WorkstationCode, "validation_failed", ex.Message, cancellationToken);
            return;
        }

        var customer = await _dbContext.Customers.FirstOrDefaultAsync(x => x.Phone == command.CustomerPhone && !x.IsDeleted, cancellationToken);
        if (customer is null)
        {
            await PublishFailureAsync(command.ReceiptId, correlationId, command.WorkstationCode, "customer_not_found", "Клиент не найден.", cancellationToken);
            return;
        }

        var now = DateTime.UtcNow;
        await ArchiveExpiredOffersAsync(now, "system", "System", cancellationToken);

        var activeOffers = await _dbContext.Offers
            .Where(x => !x.IsDeleted
                && x.StatusType == "Active"
                && x.StartDate <= now
                && x.EndDate >= now
                && (x.OwnerCustomerId == null || x.OwnerCustomerId == customer.Id))
            .ToListAsync(cancellationToken);

        var offers = activeOffers
            .Where(x => string.IsNullOrWhiteSpace(x.Code))
            .Where(x => x.MinReceiptAmount <= command.InitialAmount)
            .Where(x => MatchesApplicability(x, command.Items))
            .ToList();

        Offer? appliedCoupon = null;
        if (!string.IsNullOrWhiteSpace(command.CouponCode))
        {
            var requestedCode = NormalizeCouponCode(command.CouponCode) ?? string.Empty;
            var allCoupons = await _dbContext.Offers
                .Where(x => x.Code != null && x.Code != string.Empty)
                .ToListAsync(cancellationToken);
            var coupon = allCoupons.FirstOrDefault(x => string.Equals(NormalizeCouponCode(x.Code), requestedCode, StringComparison.OrdinalIgnoreCase));
            var couponError = ValidateRequestedCoupon(coupon, requestedCode, customer.Id, now, command.InitialAmount, command.Items);
            if (couponError is not null)
            {
                await PublishFailureAsync(command.ReceiptId, correlationId, command.WorkstationCode, "coupon_not_applicable", couponError, cancellationToken);
                return;
            }

            appliedCoupon = coupon;
            offers.Add(coupon!);
        }

        var warnings = new List<string>();
        var rawDiscountAmount = RoundMoney(offers.Sum(offer => CalculateDiscountForOffer(offer, command.InitialAmount, command.Items)));
        var maxDiscountAmount = MaxReducingAmount(command.InitialAmount);
        var discountAmount = RoundMoney(Math.Min(rawDiscountAmount, maxDiscountAmount));
        if (rawDiscountAmount > discountAmount)
        {
            warnings.Add($"Скидка ограничена до {discountAmount:0.##} руб., чтобы оставить минимум 1 рубль к оплате.");
        }

        var interimAmount = RoundMoney(Math.Max(0m, command.InitialAmount - discountAmount));
        var requestedBonuses = RoundMoney(command.RequestedBonuses);
        var bonusesAvailableByBalance = RoundMoney(Math.Min(requestedBonuses, customer.BonusBalance));
        if (requestedBonuses > customer.BonusBalance)
        {
            warnings.Add($"Запрошено {requestedBonuses:0.##} бонусов, но на счёте доступно {customer.BonusBalance:0.##}. Списание ограничено доступным балансом.");
        }

        var maxBonusesByReceipt = MaxReducingAmount(interimAmount);
        var spentBonuses = RoundMoney(Math.Min(bonusesAvailableByBalance, maxBonusesByReceipt));
        if (requestedBonuses > 0m && bonusesAvailableByBalance > spentBonuses)
        {
            warnings.Add($"Списание бонусов ограничено до {spentBonuses:0.##}, чтобы оставить минимум 1 рубль к оплате.");
        }

        if (requestedBonuses > 0m && spentBonuses == 0m && interimAmount <= MinimumPayableAmount)
        {
            warnings.Add("Бонусы не списаны: после скидок к оплате уже осталась минимальная допустимая сумма.");
        }

        var earnedBonuses = RoundMoney(offers.Sum(offer => CalculateBonusesForOffer(offer, command.InitialAmount, command.Items)));
        var finalAmount = RoundMoney(Math.Max(0m, command.InitialAmount - discountAmount - spentBonuses));

        await using var transaction = await _dbContext.BeginTransactionAsync(cancellationToken);

        var purchase = await _dbContext.Purchases.FirstOrDefaultAsync(x => x.Id == command.ReceiptId, cancellationToken);
        if (purchase is null)
        {
            purchase = new Purchase
            {
                Id = command.ReceiptId,
                CashierId = command.CashierId,
                CustomerId = customer.Id,
                SpentBonuses = spentBonuses,
                EarnedBonuses = earnedBonuses,
                CouponId = appliedCoupon?.Id,
                CreatedAt = DateTime.UtcNow
            };
            _dbContext.Purchases.Add(purchase);
        }
        else
        {
            purchase.IsDeleted = false;
            purchase.SpentBonuses = spentBonuses;
            purchase.EarnedBonuses = earnedBonuses;
            purchase.CouponId = appliedCoupon?.Id;
            purchase.CashierId = command.CashierId;
            purchase.CustomerId = customer.Id;
        }

        var existingLinks = _dbContext.OfferPurchases.Where(x => x.PurchaseId == command.ReceiptId);
        _dbContext.OfferPurchases.RemoveRange(existingLinks);

        foreach (var offer in offers)
        {
            _dbContext.OfferPurchases.Add(new OfferPurchase
            {
                OfferId = offer.Id,
                PurchaseId = command.ReceiptId
            });
        }

        var state = await _dbContext.PurchaseProcessingStates.FirstOrDefaultAsync(x => x.PurchaseId == command.ReceiptId, cancellationToken);
        if (state is null)
        {
            state = new PurchaseProcessingState { PurchaseId = command.ReceiptId };
            _dbContext.PurchaseProcessingStates.Add(state);
        }

        state.Status = "Calculated";
        state.CorrelationId = correlationId;
        state.WorkstationCode = command.WorkstationCode;
        state.LastError = null;
        state.UpdatedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        var terminalMessage = $"Списано {spentBonuses:0.##} бонусов, начислится {earnedBonuses:0.##}";
        if (warnings.Count > 0)
        {
            terminalMessage += $". {string.Join(" ", warnings)}";
        }

        var result = new CalculateReceiptResult(
            command.ReceiptId,
            "Calculated",
            finalAmount,
            spentBonuses,
            earnedBonuses,
            discountAmount,
            new TerminalInfoDto(
                customer.Name,
                customer.Phone,
                customer.BonusBalance,
                terminalMessage),
            null,
            offers.Select(x => x.Id).ToList(),
            warnings);

        await _messagePublisher.PublishAsync(
            "loyalty.erp.events",
            "loyalty.calculated",
            "LoyaltyCalculatedEvent",
            correlationId,
            command.WorkstationCode,
            JsonSerializer.Serialize(result),
            cancellationToken);

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }

    public async Task HandleConfirmAsync(string correlationId, ConfirmReceiptCommand command, CancellationToken cancellationToken)
    {
        try
        {
            command.EnsureValid();
        }
        catch (Exception ex)
        {
            await PublishFailureAsync(command.ReceiptId, correlationId, command.WorkstationCode, "validation_failed", ex.Message, cancellationToken);
            return;
        }

        var purchase = await _dbContext.Purchases.FirstOrDefaultAsync(x => x.Id == command.ReceiptId, cancellationToken);
        if (purchase is null)
        {
            await PublishFailureAsync(command.ReceiptId, correlationId, command.WorkstationCode, "purchase_not_found", "Покупка не найдена.", cancellationToken);
            return;
        }

        await ArchiveExpiredOffersAsync(DateTime.UtcNow, "system", "System", cancellationToken);

        await using var transaction = await _dbContext.BeginTransactionAsync(cancellationToken);
        using var balanceLock = await _balanceLock.AcquireAsync(purchase.CustomerId, cancellationToken);

        var state = await _dbContext.PurchaseProcessingStates.FirstAsync(x => x.PurchaseId == command.ReceiptId, cancellationToken);
        if (state.Status == "Confirmed")
        {
            var existingCouponsToPrint = await GetPrintableCustomerCouponsAsync(purchase.CustomerId, cancellationToken);

            await _messagePublisher.PublishAsync(
                "loyalty.erp.events",
                "loyalty.confirmed",
                "ReceiptConfirmedEvent",
                correlationId,
                command.WorkstationCode,
                JsonSerializer.Serialize(new WorkflowResult(
                    command.ReceiptId,
                    "Confirmed",
                    "Покупка уже была подтверждена.",
                    existingCouponsToPrint.FirstOrDefault(),
                    existingCouponsToPrint)),
                cancellationToken);

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return;
        }

        if (state.Status == "RolledBack")
        {
            await PublishFailureAsync(command.ReceiptId, correlationId, command.WorkstationCode, "purchase_rolled_back", "Нельзя подтвердить покупку, которая уже была отменена.", cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return;
        }

        var customer = await _dbContext.Customers.FirstAsync(x => x.Id == purchase.CustomerId, cancellationToken);

        Offer? usedCoupon = null;
        if (purchase.CouponId.HasValue)
        {
            usedCoupon = await _dbContext.Offers.FirstOrDefaultAsync(x => x.Id == purchase.CouponId.Value, cancellationToken);
            if (usedCoupon is null
                || usedCoupon.IsDeleted
                || usedCoupon.StatusType != "Active"
                || usedCoupon.OwnerCustomerId != customer.Id
                || string.IsNullOrWhiteSpace(usedCoupon.Code)
                || usedCoupon.EndDate < DateTime.UtcNow)
            {
                await PublishFailureAsync(command.ReceiptId, correlationId, command.WorkstationCode, "coupon_not_available", "Купон уже недействителен или не принадлежит покупателю.", cancellationToken);
                if (transaction is not null)
                {
                    await transaction.CommitAsync(cancellationToken);
                }

                return;
            }
        }

        if (customer.BonusBalance < purchase.SpentBonuses)
        {
            await PublishFailureAsync(command.ReceiptId, correlationId, command.WorkstationCode, "not_enough_bonuses", "Недостаточно бонусов для подтверждения покупки.", cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return;
        }

        var balanceBefore = customer.BonusBalance;
        var balanceAfterRedeem = balanceBefore;
        if (purchase.SpentBonuses > 0)
        {
            balanceAfterRedeem = RoundMoney(balanceBefore - purchase.SpentBonuses);
            AddBonusOperation(customer.Id, purchase.Id, "Redeem", -purchase.SpentBonuses, balanceBefore, balanceAfterRedeem, "Purchase", "Списание бонусов при покупке", purchase.CashierId.ToString(), AppRoles.Cashier);
        }

        var balanceAfterAccrual = RoundMoney(balanceAfterRedeem + purchase.EarnedBonuses);
        if (purchase.EarnedBonuses > 0)
        {
            AddBonusOperation(customer.Id, purchase.Id, "Accrual", purchase.EarnedBonuses, balanceAfterRedeem, balanceAfterAccrual, "Purchase", "Начисление бонусов за покупку", purchase.CashierId.ToString(), AppRoles.Cashier);
        }

        customer.BonusBalance = balanceAfterAccrual;

        if (usedCoupon is not null)
        {
            usedCoupon.StatusType = "Archived";
            usedCoupon.IsDeleted = false;
            _dbContext.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                EntityName = "Offer",
                EntityId = usedCoupon.Id.ToString(),
                Action = "CouponUsedArchived",
                PerformedBy = purchase.CashierId.ToString(),
                PerformedRole = AppRoles.Cashier,
                DetailsJson = JsonSerializer.Serialize(new { CouponId = usedCoupon.Id, CouponCode = usedCoupon.Code, PurchaseId = purchase.Id, CustomerId = customer.Id }),
                CreatedAt = DateTime.UtcNow
            });
        }

        state.Status = "Confirmed";
        state.UpdatedAt = DateTime.UtcNow;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityName = "Purchase",
            EntityId = purchase.Id.ToString(),
            Action = "Confirmed",
            PerformedBy = purchase.CashierId.ToString(),
            PerformedRole = AppRoles.Cashier,
            DetailsJson = JsonSerializer.Serialize(new { purchase.Id, purchase.SpentBonuses, purchase.EarnedBonuses, purchase.CouponId, customer.BonusBalance }),
            CreatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        var couponsToPrint = await GetPrintableCustomerCouponsAsync(customer.Id, cancellationToken);
        var result = new WorkflowResult(
            command.ReceiptId,
            "Confirmed",
            "Покупка подтверждена.",
            couponsToPrint.FirstOrDefault(),
            couponsToPrint);

        await _messagePublisher.PublishAsync(
            "loyalty.erp.events",
            "loyalty.confirmed",
            "ReceiptConfirmedEvent",
            correlationId,
            command.WorkstationCode,
            JsonSerializer.Serialize(result),
            cancellationToken);

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }

    public async Task HandleRollbackAsync(string correlationId, RollbackReceiptCommand command, CancellationToken cancellationToken)
    {
        try
        {
            command.EnsureValid();
        }
        catch (Exception ex)
        {
            await PublishFailureAsync(command.ReceiptId, correlationId, command.WorkstationCode, "validation_failed", ex.Message, cancellationToken);
            return;
        }

        var purchase = await _dbContext.Purchases.FirstOrDefaultAsync(x => x.Id == command.ReceiptId, cancellationToken);
        if (purchase is null)
        {
            await PublishFailureAsync(command.ReceiptId, correlationId, command.WorkstationCode, "purchase_not_found", "Покупка не найдена.", cancellationToken);
            return;
        }

        await using var transaction = await _dbContext.BeginTransactionAsync(cancellationToken);
        using var balanceLock = await _balanceLock.AcquireAsync(purchase.CustomerId, cancellationToken);

        var state = await _dbContext.PurchaseProcessingStates.FirstAsync(x => x.PurchaseId == command.ReceiptId, cancellationToken);
        if (state.Status == "RolledBack")
        {
            await PublishRollbackResultAsync(command, correlationId, "Покупка уже была отменена.", cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            return;
        }

        if (state.Status == "Confirmed")
        {
            var customer = await _dbContext.Customers.FirstAsync(x => x.Id == purchase.CustomerId, cancellationToken);

            var balance = customer.BonusBalance;
            if (purchase.SpentBonuses > 0)
            {
                var afterRefund = RoundMoney(balance + purchase.SpentBonuses);
                AddBonusOperation(customer.Id, purchase.Id, "RedeemRollback", purchase.SpentBonuses, balance, afterRefund, "Rollback", "Возврат ранее списанных бонусов при отмене покупки", purchase.CashierId.ToString(), AppRoles.Cashier);
                balance = afterRefund;
            }

            if (purchase.EarnedBonuses > 0)
            {
                var afterReversal = RoundMoney(balance - purchase.EarnedBonuses);
                AddBonusOperation(customer.Id, purchase.Id, "AccrualRollback", -purchase.EarnedBonuses, balance, afterReversal, "Rollback", "Отмена ранее начисленных бонусов при отмене покупки", purchase.CashierId.ToString(), AppRoles.Cashier);
                balance = afterReversal;
            }

            customer.BonusBalance = balance;

            // Применённый купон уже считается использованным после успешного подтверждения покупки.
            // При откате чека связь покупки с купоном снимается, но сам купон остаётся в архиве.
        }

        var links = _dbContext.OfferPurchases.Where(x => x.PurchaseId == command.ReceiptId);
        _dbContext.OfferPurchases.RemoveRange(links);

        purchase.IsDeleted = true;
        purchase.CouponId = null;

        state.Status = "RolledBack";
        state.UpdatedAt = DateTime.UtcNow;
        state.LastError = command.Reason;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityName = "Purchase",
            EntityId = purchase.Id.ToString(),
            Action = "RolledBack",
            PerformedBy = purchase.CashierId.ToString(),
            PerformedRole = AppRoles.Cashier,
            DetailsJson = JsonSerializer.Serialize(new { purchase.Id, command.Reason }),
            CreatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        await PublishRollbackResultAsync(command, correlationId, "Покупка откатена.", cancellationToken);

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }

    private async Task PublishRollbackResultAsync(RollbackReceiptCommand command, string correlationId, string message, CancellationToken cancellationToken)
    {
        var result = new WorkflowResult(command.ReceiptId, "RolledBack", message);

        await _messagePublisher.PublishAsync(
            "loyalty.erp.events",
            "loyalty.rolledback",
            "ReceiptRolledBackEvent",
            correlationId,
            command.WorkstationCode,
            JsonSerializer.Serialize(result),
            cancellationToken);
    }

    private async Task PublishFailureAsync(
        int receiptId,
        string correlationId,
        string workstationCode,
        string errorCode,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        var result = new LoyaltyFailedEvent(receiptId, errorCode, errorMessage);

        await _messagePublisher.PublishAsync(
            "loyalty.erp.events",
            "loyalty.failed",
            "LoyaltyFailedEvent",
            correlationId,
            workstationCode,
            JsonSerializer.Serialize(result),
            cancellationToken);
    }

    private async Task<IReadOnlyCollection<CouponPrintDto>> GetPrintableCustomerCouponsAsync(int customerId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        await ArchiveExpiredOffersAsync(now, "system", "System", cancellationToken);

        var coupons = await _dbContext.Offers
            .Where(x => !x.IsDeleted
                && x.StatusType == "Active"
                && x.StartDate <= now
                && x.EndDate >= now
                && x.Code != null
                && x.Code != string.Empty
                && x.OwnerCustomerId == customerId)
            .OrderBy(x => x.EndDate)
            .ThenBy(x => x.Name)
            .ToListAsync(cancellationToken);

        return coupons.Select(ToCouponPrintDto).ToList();
    }

    private async Task ArchiveExpiredOffersAsync(DateTime now, string performedBy, string performedRole, CancellationToken cancellationToken)
    {
        var expiredOffers = await _dbContext.Offers
            .Where(x => !x.IsDeleted
                && ((x.StatusType == "Active" && x.EndDate < now)
                    || (x.StatusType != "Active" && x.StatusType != "Archived")))
            .ToListAsync(cancellationToken);

        if (expiredOffers.Count == 0)
        {
            return;
        }

        foreach (var offer in expiredOffers)
        {
            var action = offer.StatusType == "Active" ? "ExpiredArchived" : "InvalidStatusArchived";
            offer.StatusType = "Archived";
            offer.IsDeleted = false;
            _dbContext.AuditLogs.Add(new AuditLog
            {
                Id = Guid.NewGuid(),
                EntityName = "Offer",
                EntityId = offer.Id.ToString(),
                Action = action,
                PerformedBy = performedBy,
                PerformedRole = performedRole,
                DetailsJson = JsonSerializer.Serialize(new { offer.Id, offer.Name, offer.EndDate }),
                CreatedAt = now
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private static CouponPrintDto ToCouponPrintDto(Offer offer)
        => new(offer.Code!, offer.Description ?? offer.Name, offer.EndDate);


    private static string? ValidateRequestedCoupon(
        Offer? coupon,
        string requestedCode,
        int customerId,
        DateTime now,
        decimal initialAmount,
        IReadOnlyCollection<SaleItemDto> items)
    {
        if (coupon is null || coupon.IsDeleted)
        {
            return $"Промокод {requestedCode} не найден.";
        }

        if (coupon.OwnerCustomerId != customerId)
        {
            return $"Промокод {requestedCode} закреплён за другим покупателем.";
        }

        if (!string.Equals(coupon.StatusType, "Active", StringComparison.OrdinalIgnoreCase))
        {
            return $"Промокод {requestedCode} не активен или уже использован.";
        }

        if (coupon.StartDate > now)
        {
            return $"Промокод {requestedCode} ещё не действует. Начало действия: {coupon.StartDate:dd.MM.yyyy HH:mm}.";
        }

        if (coupon.EndDate < now)
        {
            return $"Промокод {requestedCode} истёк {coupon.EndDate:dd.MM.yyyy HH:mm}.";
        }

        if (coupon.MinReceiptAmount > initialAmount)
        {
            return $"Промокод {requestedCode} не применим: минимальная сумма чека {coupon.MinReceiptAmount:0.##} руб., текущая сумма {initialAmount:0.##} руб.";
        }

        if (string.Equals(coupon.Applicability, "Product", StringComparison.OrdinalIgnoreCase)
            && !items.Any(x => coupon.TargetProductId.HasValue && x.ProductId == coupon.TargetProductId.Value))
        {
            return $"Промокод {requestedCode} не применим: в чеке нет товара №{coupon.TargetProductId}.";
        }

        if (string.Equals(coupon.Applicability, "Category", StringComparison.OrdinalIgnoreCase)
            && !items.Any(x => coupon.TargetCategoryId.HasValue && x.CategoryId == coupon.TargetCategoryId.Value))
        {
            return $"Промокод {requestedCode} не применим: в чеке нет товаров категории №{coupon.TargetCategoryId}.";
        }

        var applicableBase = GetApplicableBaseAmount(coupon, initialAmount, items);
        if (applicableBase <= 0m)
        {
            return $"Промокод {requestedCode} не применим к товарам в этом чеке.";
        }

        if (string.Equals(coupon.DiscountType, "Fixed", StringComparison.OrdinalIgnoreCase)
            && coupon.DiscountValue >= applicableBase)
        {
            return $"Промокод {requestedCode} не применим: фиксированная скидка {coupon.DiscountValue:0.##} руб. не может полностью закрыть применимую сумму {applicableBase:0.##} руб. Должен остаться минимум 1 рубль к оплате.";
        }

        var discount = CalculateDiscountForOffer(coupon, initialAmount, items);
        if (discount <= 0m && coupon.DiscountValue > 0m)
        {
            return $"Промокод {requestedCode} не дал скидку для этой покупки.";
        }

        return null;
    }

    private static decimal MaxReducingAmount(decimal amount)
        => amount <= MinimumPayableAmount ? 0m : RoundMoney(amount - MinimumPayableAmount);

    private static string? NormalizeCouponCode(string? code)
        => string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToUpperInvariant();

    private void AddBonusOperation(
        int customerId,
        int? purchaseId,
        string operationType,
        decimal amount,
        decimal balanceBefore,
        decimal balanceAfter,
        string source,
        string description,
        string? performedBy,
        string? performedRole)
    {
        _dbContext.BonusOperations.Add(new BonusOperation
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            PurchaseId = purchaseId,
            OperationType = operationType,
            Amount = RoundMoney(amount),
            BalanceBefore = RoundMoney(balanceBefore),
            BalanceAfter = RoundMoney(balanceAfter),
            Source = source,
            Description = description,
            PerformedBy = performedBy,
            PerformedRole = performedRole,
            CreatedAt = DateTime.UtcNow
        });
    }

    private static bool MatchesApplicability(Offer offer, IReadOnlyCollection<SaleItemDto> items)
        => GetApplicableBaseAmount(offer, 1m, items) > 0m || string.Equals(offer.Applicability, "AllReceipt", StringComparison.OrdinalIgnoreCase);

    private static decimal CalculateDiscountForOffer(Offer offer, decimal initialAmount, IReadOnlyCollection<SaleItemDto> items)
    {
        var baseAmount = GetApplicableBaseAmount(offer, initialAmount, items);
        if (baseAmount <= 0)
        {
            return 0m;
        }

        return string.Equals(offer.DiscountType, "Percent", StringComparison.OrdinalIgnoreCase)
            ? RoundMoney(baseAmount * offer.DiscountValue / 100m)
            : RoundMoney(Math.Min(baseAmount, offer.DiscountValue));
    }

    private static decimal CalculateBonusesForOffer(Offer offer, decimal initialAmount, IReadOnlyCollection<SaleItemDto> items)
    {
        var baseAmount = GetApplicableBaseAmount(offer, initialAmount, items);
        if (baseAmount <= 0)
        {
            return 0m;
        }

        return string.Equals(offer.BonusAccrualType, "Percent", StringComparison.OrdinalIgnoreCase)
            ? RoundMoney(baseAmount * offer.BonusValue / 100m)
            : RoundMoney(offer.BonusValue);
    }

    private static decimal GetApplicableBaseAmount(Offer offer, decimal initialAmount, IReadOnlyCollection<SaleItemDto> items)
    {
        if (string.Equals(offer.Applicability, "Product", StringComparison.OrdinalIgnoreCase))
        {
            return items.Where(x => offer.TargetProductId.HasValue && x.ProductId == offer.TargetProductId.Value).Sum(x => x.Price * x.Quantity);
        }

        if (string.Equals(offer.Applicability, "Category", StringComparison.OrdinalIgnoreCase))
        {
            return items.Where(x => offer.TargetCategoryId.HasValue && x.CategoryId == offer.TargetCategoryId.Value).Sum(x => x.Price * x.Quantity);
        }

        return initialAmount;
    }

    private static decimal RoundMoney(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
