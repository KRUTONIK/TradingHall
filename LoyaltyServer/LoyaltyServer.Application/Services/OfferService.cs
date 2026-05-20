using System.Text.Json;
using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Common.Validation;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LoyaltyServer.Application.Services;

public sealed class OfferService
{
    private readonly ILoyaltyDbContext _dbContext;
    private readonly ILoyaltySmsService _smsGateway;
    private readonly ITradingHallErpClient? _erpGateway;
    private readonly ILogger<OfferService>? _logger;

    public OfferService(ILoyaltyDbContext dbContext, ILoyaltySmsService smsGateway, ITradingHallErpClient? erpGateway = null, ILogger<OfferService>? logger = null)
    {
        _dbContext = dbContext;
        _smsGateway = smsGateway;
        _erpGateway = erpGateway;
        _logger = logger;
    }

    public async Task<OfferDto> CreateAsync(CreateOfferRequest request, string performedBy, string performedRole, CancellationToken cancellationToken)
    {
        request.EnsureValid();
        await ArchiveExpiredOffersAsync(DateTime.UtcNow, "system", "System", cancellationToken);
        var ownerCustomerId = await ResolveOwnerCustomerIdAsync(request, cancellationToken);
        var code = NormalizeCouponCode(request.Code);
        await EnsureUniqueCouponCodeAsync(code, ignoredOfferId: null, cancellationToken);

        await using var transaction = await _dbContext.BeginTransactionAsync(cancellationToken);

        var offer = new Offer
        {
            StatusType = NormalizeStatusForDates(request.StatusType, request.EndDate),
            Code = code,
            OwnerCustomerId = ownerCustomerId,
            Name = request.Name.Trim(),
            Description = request.Description!.Trim(),
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            DiscountType = request.DiscountType,
            DiscountValue = request.DiscountValue,
            BonusAccrualType = request.BonusAccrualType,
            BonusValue = request.BonusValue,
            Applicability = request.Applicability,
            TargetProductId = request.Applicability == "Product" ? request.TargetProductId : null,
            TargetCategoryId = request.Applicability == "Category" ? request.TargetCategoryId : null,
            MinReceiptAmount = request.MinReceiptAmount,
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Offers.Add(offer);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _dbContext.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityName = "Offer",
            EntityId = offer.Id.ToString(),
            Action = "Created",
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

        await NotifyOwnerIfNeededAsync(offer, cancellationToken);
        return await MapAsync(offer, cancellationToken);
    }

    public async Task<OfferDto> UpdateAsync(int id, CreateOfferRequest request, string performedBy, string performedRole, CancellationToken cancellationToken)
    {
        request.EnsureValid();
        await ArchiveExpiredOffersAsync(DateTime.UtcNow, "system", "System", cancellationToken);
        var ownerCustomerId = await ResolveOwnerCustomerIdAsync(request, cancellationToken);
        var code = NormalizeCouponCode(request.Code);
        await EnsureUniqueCouponCodeAsync(code, ignoredOfferId: id, cancellationToken);

        await using var transaction = await _dbContext.BeginTransactionAsync(cancellationToken);

        var offer = await _dbContext.Offers.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("offer_not_found", "Акция или купон не найдены.");

        offer.StatusType = NormalizeStatusForDates(request.StatusType, request.EndDate);
        offer.Code = code;
        offer.OwnerCustomerId = ownerCustomerId;
        offer.Name = request.Name.Trim();
        offer.Description = request.Description!.Trim();
        offer.StartDate = request.StartDate;
        offer.EndDate = request.EndDate;
        offer.DiscountType = request.DiscountType;
        offer.DiscountValue = request.DiscountValue;
        offer.BonusAccrualType = request.BonusAccrualType;
        offer.BonusValue = request.BonusValue;
        offer.Applicability = request.Applicability;
        offer.TargetProductId = request.Applicability == "Product" ? request.TargetProductId : null;
        offer.TargetCategoryId = request.Applicability == "Category" ? request.TargetCategoryId : null;
        offer.MinReceiptAmount = request.MinReceiptAmount;
        offer.IsDeleted = false;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityName = "Offer",
            EntityId = offer.Id.ToString(),
            Action = "Updated",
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

        await NotifyOwnerIfNeededAsync(offer, cancellationToken);
        return await MapAsync(offer, cancellationToken);
    }

    public async Task ArchiveAsync(int id, string performedBy, string performedRole, CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            throw new ValidationExceptionEx("Идентификатор акции или купона должен быть положительным.");
        }

        await ArchiveExpiredOffersAsync(DateTime.UtcNow, "system", "System", cancellationToken);

        await using var transaction = await _dbContext.BeginTransactionAsync(cancellationToken);
        var offer = await _dbContext.Offers.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException("offer_not_found", "Акция или купон не найдены.");

        offer.IsDeleted = false;
        offer.StatusType = "Archived";

        _dbContext.AuditLogs.Add(new AuditLog
        {
            Id = Guid.NewGuid(),
            EntityName = "Offer",
            EntityId = offer.Id.ToString(),
            Action = "Archived",
            PerformedBy = performedBy,
            PerformedRole = performedRole,
            DetailsJson = JsonSerializer.Serialize(new { offer.Id, offer.Name }),
            CreatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }

    public async Task<IReadOnlyCollection<OfferDto>> GetCatalogAsync(CancellationToken cancellationToken)
    {
        await ArchiveExpiredOffersAsync(DateTime.UtcNow, "system", "System", cancellationToken);

        var offers = await _dbContext.Offers
            .OrderByDescending(x => x.StartDate)
            .ToListAsync(cancellationToken);

        var ownerPhones = await LoadOwnerPhonesAsync(offers, cancellationToken);
        var references = await LoadReferenceNamesAsync(offers, cancellationToken);
        return offers.Select(x => Map(
            x,
            ownerPhones.GetValueOrDefault(x.OwnerCustomerId ?? 0),
            references.ProductNames.GetValueOrDefault(x.TargetProductId ?? 0),
            references.CategoryNames.GetValueOrDefault(x.TargetCategoryId ?? 0))).ToList();
    }

    public async Task<IReadOnlyCollection<OfferDto>> GetActiveForCustomerAsync(string phone, CancellationToken cancellationToken)
    {
        PhoneValidator.EnsureValid(phone);
        var customer = await _dbContext.Customers.FirstOrDefaultAsync(x => x.Phone == phone && !x.IsDeleted, cancellationToken)
            ?? throw new NotFoundException("customer_not_found", "Клиент не найден.");

        var now = DateTime.UtcNow;
        await ArchiveExpiredOffersAsync(now, "system", "System", cancellationToken);

        var offers = await _dbContext.Offers
            .Where(x => !x.IsDeleted
                && x.StatusType == "Active"
                && x.StartDate <= now
                && x.EndDate >= now
                && (((x.Code == null || x.Code == string.Empty) && (x.OwnerCustomerId == null || x.OwnerCustomerId == customer.Id))
                    || (x.Code != null && x.Code != string.Empty && x.OwnerCustomerId == customer.Id)))
            .ToListAsync(cancellationToken);

        var ownerPhones = await LoadOwnerPhonesAsync(offers, cancellationToken);
        var references = await LoadReferenceNamesAsync(offers, cancellationToken);
        return offers.Select(x => Map(
            x,
            ownerPhones.GetValueOrDefault(x.OwnerCustomerId ?? 0),
            references.ProductNames.GetValueOrDefault(x.TargetProductId ?? 0),
            references.CategoryNames.GetValueOrDefault(x.TargetCategoryId ?? 0))).ToList();
    }


    private async Task EnsureUniqueCouponCodeAsync(string? code, int? ignoredOfferId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return;
        }

        var offersWithCodes = await _dbContext.Offers
            .Where(x => x.Code != null && x.Code != string.Empty && !x.IsDeleted)
            .ToListAsync(cancellationToken);

        var duplicate = offersWithCodes.Any(x => (!ignoredOfferId.HasValue || x.Id != ignoredOfferId.Value)
            && string.Equals(NormalizeCouponCode(x.Code), code, StringComparison.OrdinalIgnoreCase));

        if (duplicate)
        {
            throw new ConflictException("coupon_code_exists", $"Промокод {code} уже существует. Укажите другой промокод.");
        }
    }

    private async Task<int?> ResolveOwnerCustomerIdAsync(CreateOfferRequest request, CancellationToken cancellationToken)
    {
        var code = NormalizeCouponCode(request.Code);
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(request.OwnerCustomerPhone))
        {
            var phone = request.OwnerCustomerPhone;
            PhoneValidator.EnsureValid(phone);
            var customer = await _dbContext.Customers.FirstOrDefaultAsync(x => x.Phone == phone && !x.IsDeleted, cancellationToken)
                ?? throw new NotFoundException("customer_not_found", "Покупатель с указанным телефоном не найден.");
            return customer.Id;
        }

        if (request.OwnerCustomerId.HasValue)
        {
            var exists = await _dbContext.Customers.AnyAsync(x => x.Id == request.OwnerCustomerId.Value && !x.IsDeleted, cancellationToken);
            if (!exists)
            {
                throw new NotFoundException("customer_not_found", "Покупатель с указанным идентификатором не найден.");
            }

            return request.OwnerCustomerId.Value;
        }

        throw new ValidationExceptionEx("Для купона нужно указать телефон покупателя.");
    }

    private async Task NotifyOwnerIfNeededAsync(Offer offer, CancellationToken cancellationToken)
    {
        if (!offer.OwnerCustomerId.HasValue)
        {
            return;
        }

        var customer = await _dbContext.Customers.FirstOrDefaultAsync(x => x.Id == offer.OwnerCustomerId.Value && !x.IsDeleted, cancellationToken);
        if (customer is null)
        {
            return;
        }

        var codePart = string.IsNullOrWhiteSpace(offer.Code) ? string.Empty : $" Код: {offer.Code}.";
        try
        {
            await _smsGateway.SendTextAsync(
                customer.Phone,
                "offer-notification",
                $"Новое персональное предложение: {offer.Name}.{codePart} Действует до {offer.EndDate:dd.MM.yyyy}.",
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(
                ex,
                "Offer {OfferId} was saved, but SMS notification to customer {CustomerId} was not sent.",
                offer.Id,
                offer.OwnerCustomerId.Value);
        }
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

    private static string NormalizeStatusForDates(string statusType, DateTime endDate)
        => statusType == "Active" && endDate < DateTime.UtcNow ? "Archived" : statusType;

    private async Task<OfferDto> MapAsync(Offer offer, CancellationToken cancellationToken)
    {
        string? ownerPhone = null;
        if (offer.OwnerCustomerId.HasValue)
        {
            ownerPhone = await _dbContext.Customers
                .Where(x => x.Id == offer.OwnerCustomerId.Value)
                .Select(x => x.Phone)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var references = await LoadReferenceNamesAsync(new[] { offer }, cancellationToken);
        return Map(
            offer,
            ownerPhone,
            references.ProductNames.GetValueOrDefault(offer.TargetProductId ?? 0),
            references.CategoryNames.GetValueOrDefault(offer.TargetCategoryId ?? 0));
    }

    private async Task<Dictionary<int, string>> LoadOwnerPhonesAsync(IReadOnlyCollection<Offer> offers, CancellationToken cancellationToken)
    {
        var ownerIds = offers
            .Where(x => x.OwnerCustomerId.HasValue)
            .Select(x => x.OwnerCustomerId!.Value)
            .Distinct()
            .ToList();

        if (ownerIds.Count == 0)
        {
            return new Dictionary<int, string>();
        }

        return await _dbContext.Customers
            .Where(x => ownerIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Phone, cancellationToken);
    }

    private async Task<(Dictionary<int, string> ProductNames, Dictionary<int, string> CategoryNames)> LoadReferenceNamesAsync(IReadOnlyCollection<Offer> offers, CancellationToken cancellationToken)
    {
        var productIds = offers
            .Where(x => x.Applicability == "Product" && x.TargetProductId.HasValue)
            .Select(x => x.TargetProductId!.Value)
            .Distinct()
            .ToHashSet();

        var categoryIds = offers
            .Where(x => x.Applicability == "Category" && x.TargetCategoryId.HasValue)
            .Select(x => x.TargetCategoryId!.Value)
            .Distinct()
            .ToHashSet();

        if (_erpGateway is null || (productIds.Count == 0 && categoryIds.Count == 0))
        {
            return (new Dictionary<int, string>(), new Dictionary<int, string>());
        }

        var productNames = new Dictionary<int, string>();
        var categoryNames = new Dictionary<int, string>();

        try
        {
            if (productIds.Count > 0)
            {
                var products = await _erpGateway.GetProductsAsync(string.Empty, cancellationToken);
                productNames = products
                    .Where(x => productIds.Contains(x.Id))
                    .GroupBy(x => x.Id)
                    .ToDictionary(x => x.Key, x => x.First().Name);
            }

            if (categoryIds.Count > 0)
            {
                var categories = await _erpGateway.GetCategoriesAsync(string.Empty, cancellationToken);
                categoryNames = categories
                    .Where(x => categoryIds.Contains(x.Id))
                    .GroupBy(x => x.Id)
                    .ToDictionary(x => x.Key, x => x.First().Name);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return (new Dictionary<int, string>(), new Dictionary<int, string>());
        }

        return (productNames, categoryNames);
    }

    private static OfferDto Map(Offer offer, string? ownerPhone, string? targetProductName = null, string? targetCategoryName = null)
    {
        return new OfferDto(
            offer.Id,
            offer.StatusType,
            offer.Code,
            offer.OwnerCustomerId,
            offer.Name,
            offer.Description,
            offer.StartDate,
            offer.EndDate,
            offer.DiscountType,
            offer.DiscountValue,
            offer.BonusAccrualType,
            offer.BonusValue,
            offer.Applicability,
            offer.TargetProductId,
            offer.TargetCategoryId,
            offer.MinReceiptAmount)
        {
            OwnerCustomerPhone = ownerPhone,
            TargetProductName = targetProductName,
            TargetCategoryName = targetCategoryName
        };
    }

    private static string? NormalizeCouponCode(string? code)
        => string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToUpperInvariant();
}
