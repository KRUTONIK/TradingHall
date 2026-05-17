using System.Security.Cryptography;
using System.Text.Json;
using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Common.Security;
using LoyaltyServer.Application.Common.Validation;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LoyaltyServer.Application.Services;

public sealed class CustomerService
{
    private readonly ILoyaltyDbContext _dbContext;
    private readonly ILoyaltySmsService _smsGateway;
    private readonly ICustomerBalanceLock _balanceLock;

    public CustomerService(ILoyaltyDbContext dbContext, ILoyaltySmsService smsGateway, ICustomerBalanceLock balanceLock)
    {
        _dbContext = dbContext;
        _smsGateway = smsGateway;
        _balanceLock = balanceLock;
    }

    public async Task<CustomerDto> RegisterAsync(CustomerRegisterRequest request, CancellationToken cancellationToken)
    {
        request.EnsureValid();
        if (await _dbContext.Customers.AnyAsync(x => x.Phone == request.Phone, cancellationToken))
        {
            throw new ConflictException("customer_exists", "Клиент с таким телефоном уже существует.");
        }

        await using var transaction = await _dbContext.BeginTransactionAsync(cancellationToken);

        var customer = new Customer
        {
            Phone = request.Phone,
            Name = request.Name.Trim(),
            BonusBalance = 0m,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Customers.Add(customer);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _dbContext.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityName = "Customer",
            EntityId = customer.Id.ToString(),
            Action = "Registered",
            PerformedBy = request.Phone,
            PerformedRole = "Anonymous",
            DetailsJson = JsonSerializer.Serialize(new { request.Phone, request.Name }),
            CreatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        await _smsGateway.SendTextAsync(request.Phone, "welcome", $"Здравствуйте, {customer.Name}! Регистрация в программе лояльности завершена.", cancellationToken);

        return new CustomerDto(customer.Id, customer.Phone, customer.Name, customer.BonusBalance);
    }

    public async Task<CustomerDto> GetByPhoneAsync(string phone, CancellationToken cancellationToken)
    {
        PhoneValidator.EnsureValid(phone);
        var customer = await _dbContext.Customers.FirstOrDefaultAsync(x => x.Phone == phone && !x.IsDeleted, cancellationToken)
            ?? throw new NotFoundException("customer_not_found", "Клиент не найден.");

        return new CustomerDto(customer.Id, customer.Phone, customer.Name, customer.BonusBalance);
    }

    public Task<IReadOnlyCollection<CustomerBonusHistoryItemDto>> GetHistoryAsync(string phone, CancellationToken cancellationToken)
        => GetHistoryAsync(phone, null, null, cancellationToken);

    public async Task<IReadOnlyCollection<CustomerBonusHistoryItemDto>> GetHistoryAsync(string phone, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        PhoneValidator.EnsureValid(phone);
        ValidationRules.DateRange(fromUtc, toUtc, "Дата окончания истории должна быть позже даты начала.");

        var customer = await _dbContext.Customers.FirstOrDefaultAsync(x => x.Phone == phone && !x.IsDeleted, cancellationToken)
            ?? throw new NotFoundException("customer_not_found", "Клиент не найден.");

        var hasLedgerOperations = await _dbContext.BonusOperations
            .AnyAsync(x => x.CustomerId == customer.Id, cancellationToken);

        if (hasLedgerOperations)
        {
            var operationsQuery = _dbContext.BonusOperations
                .Where(x => x.CustomerId == customer.Id);

            if (fromUtc.HasValue)
            {
                operationsQuery = operationsQuery.Where(x => x.CreatedAt >= fromUtc.Value);
            }

            if (toUtc.HasValue)
            {
                operationsQuery = operationsQuery.Where(x => x.CreatedAt < toUtc.Value);
            }

            return await operationsQuery
                .OrderByDescending(x => x.CreatedAt)
                .ThenByDescending(x => x.Id)
                .Select(x => new CustomerBonusHistoryItemDto(
                    x.Id,
                    x.CustomerId,
                    x.PurchaseId,
                    x.OperationType,
                    x.Amount,
                    x.BalanceBefore,
                    x.BalanceAfter,
                    x.Source,
                    x.Description,
                    x.PerformedBy,
                    x.PerformedRole,
                    x.CreatedAt))
                .ToListAsync(cancellationToken);
        }

        // Совместимость со старыми данными/тестовыми БД, где ещё нет ledger-записей.
        var legacyOperations = new List<CustomerBonusHistoryItemDto>();
        var purchasesQuery =
            from purchase in _dbContext.Purchases
            join state in _dbContext.PurchaseProcessingStates on purchase.Id equals state.PurchaseId
            where purchase.CustomerId == customer.Id && !purchase.IsDeleted && state.Status == "Confirmed"
            select purchase;

        if (fromUtc.HasValue)
        {
            purchasesQuery = purchasesQuery.Where(x => x.CreatedAt >= fromUtc.Value);
        }

        if (toUtc.HasValue)
        {
            purchasesQuery = purchasesQuery.Where(x => x.CreatedAt < toUtc.Value);
        }

        var purchases = await purchasesQuery
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

        foreach (var purchase in purchases)
        {
            if (purchase.SpentBonuses > 0)
            {
                legacyOperations.Add(new CustomerBonusHistoryItemDto(Guid.NewGuid(), customer.Id, purchase.Id, "Redeem", -purchase.SpentBonuses, 0m, 0m, "Purchase", "Списание бонусов при покупке", purchase.CashierId.ToString(), AppRoles.Cashier, purchase.CreatedAt));
            }

            if (purchase.EarnedBonuses > 0)
            {
                legacyOperations.Add(new CustomerBonusHistoryItemDto(Guid.NewGuid(), customer.Id, purchase.Id, "Accrual", purchase.EarnedBonuses, 0m, 0m, "Purchase", "Начисление бонусов за покупку", purchase.CashierId.ToString(), AppRoles.Cashier, purchase.CreatedAt));
            }
        }

        return legacyOperations.OrderByDescending(x => x.CreatedAt).ToList();
    }

    public async Task<object> RequestPhoneChangeAsync(RequestPhoneChangeRequest request, CancellationToken cancellationToken)
    {
        request.EnsureValid();
        var customer = await _dbContext.Customers.FirstOrDefaultAsync(x =>
                x.Phone == request.OldPhone
                && x.Name == request.Name
                && !x.IsDeleted,
            cancellationToken)
            ?? throw new NotFoundException("customer_not_found", "Клиент не найден.");

        if (await _dbContext.Customers.AnyAsync(x => x.Phone == request.NewPhone && !x.IsDeleted, cancellationToken))
        {
            throw new ConflictException("phone_already_taken", "Новый номер уже используется.");
        }

        var code = RandomNumberGenerator.GetInt32(100000, 999999).ToString();

        _dbContext.SmsChallenges.Add(new SmsChallenge
        {
            Id = Guid.NewGuid(),
            Phone = request.NewPhone,
            Purpose = "change-phone",
            Code = code,
            PayloadJson = JsonSerializer.Serialize(request),
            ExpiresAt = DateTime.UtcNow.AddMinutes(10),
            CreatedAt = DateTime.UtcNow
        });

        _dbContext.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityName = "Customer",
            EntityId = customer.Id.ToString(),
            Action = "PhoneChangeRequested",
            PerformedBy = request.OldPhone,
            PerformedRole = AppRoles.Client,
            DetailsJson = JsonSerializer.Serialize(request),
            CreatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        await _smsGateway.SendCodeAsync(request.NewPhone, "change-phone", code, cancellationToken);

        return new { status = "code_sent", newPhone = request.NewPhone, expiresInSeconds = 600 };
    }

    public async Task<CustomerDto> ConfirmPhoneChangeAsync(ConfirmPhoneChangeRequest request, CancellationToken cancellationToken)
    {
        request.EnsureValid();
        await using var transaction = await _dbContext.BeginTransactionAsync(cancellationToken);

        var customer = await _dbContext.Customers.FirstOrDefaultAsync(x =>
                x.Phone == request.OldPhone
                && x.Name == request.Name
                && !x.IsDeleted,
            cancellationToken)
            ?? throw new NotFoundException("customer_not_found", "Клиент не найден.");

        var challenge = await _dbContext.SmsChallenges
            .Where(x => x.Phone == request.NewPhone && x.Purpose == "change-phone" && !x.IsUsed)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (challenge is null || challenge.Code != request.Code || challenge.ExpiresAt < DateTime.UtcNow)
        {
            throw new UnauthorizedExceptionEx("Неверный или просроченный код подтверждения.");
        }

        var originalRequest = JsonSerializer.Deserialize<RequestPhoneChangeRequest>(challenge.PayloadJson ?? "{}");
        if (originalRequest is null
            || originalRequest.OldPhone != request.OldPhone
            || originalRequest.NewPhone != request.NewPhone
            || originalRequest.Name != request.Name)
        {
            throw new ValidationExceptionEx("Параметры смены номера не совпадают с запросом на подтверждение.");
        }

        if (await _dbContext.Customers.AnyAsync(x => x.Phone == request.NewPhone && x.Id != customer.Id && !x.IsDeleted, cancellationToken))
        {
            throw new ConflictException("phone_already_taken", "Новый номер уже используется.");
        }

        challenge.IsUsed = true;
        challenge.ConfirmedAt = DateTime.UtcNow;
        customer.Phone = request.NewPhone;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityName = "Customer",
            EntityId = customer.Id.ToString(),
            Action = "PhoneChanged",
            PerformedBy = request.NewPhone,
            PerformedRole = AppRoles.Client,
            DetailsJson = JsonSerializer.Serialize(new { request.OldPhone, request.NewPhone }),
            CreatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return new CustomerDto(customer.Id, customer.Phone, customer.Name, customer.BonusBalance);
    }

    public async Task<CustomerDto> AdjustBalanceAsync(AdjustBalanceRequest request, string performedBy, string performedRole, CancellationToken cancellationToken)
    {
        request.EnsureValid();
        var customerId = await _dbContext.Customers
            .Where(x => x.Phone == request.Phone && !x.IsDeleted)
            .Select(x => (int?)x.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("customer_not_found", "Клиент не найден.");

        await using var transaction = await _dbContext.BeginTransactionAsync(cancellationToken);
        using var balanceLock = await _balanceLock.AcquireAsync(customerId, cancellationToken);

        var customer = await _dbContext.Customers.FirstAsync(x => x.Id == customerId && !x.IsDeleted, cancellationToken);
        var balanceBefore = customer.BonusBalance;
        var balanceAfter = Math.Round(balanceBefore + request.Delta, 2, MidpointRounding.AwayFromZero);
        if (balanceAfter < 0)
        {
            throw new ValidationExceptionEx("Баланс клиента не может стать отрицательным.");
        }

        customer.BonusBalance = balanceAfter;
        _dbContext.BonusOperations.Add(new BonusOperation
        {
            Id = Guid.NewGuid(),
            CustomerId = customer.Id,
            PurchaseId = null,
            OperationType = request.Delta > 0 ? "ManualAccrual" : "ManualRedeem",
            Amount = request.Delta,
            BalanceBefore = balanceBefore,
            BalanceAfter = balanceAfter,
            Source = "ManualAdjustment",
            Description = request.Reason.Trim(),
            PerformedBy = performedBy,
            PerformedRole = performedRole,
            CreatedAt = DateTime.UtcNow
        });

        _dbContext.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityName = "Customer",
            EntityId = customer.Id.ToString(),
            Action = "BalanceAdjusted",
            PerformedBy = performedBy,
            PerformedRole = performedRole,
            DetailsJson = JsonSerializer.Serialize(request),
            CreatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return new CustomerDto(customer.Id, customer.Phone, customer.Name, customer.BonusBalance);
    }
}
