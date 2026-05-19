using LoyaltyServer.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace LoyaltyServer.Infrastructure.Persistence;

public sealed class LoyaltyDbSeeder
{
    private readonly LoyaltyDbContext _dbContext;

    public LoyaltyDbSeeder(LoyaltyDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await _dbContext.Database.EnsureCreatedAsync(cancellationToken);

        var customer = await _dbContext.Customers.FirstOrDefaultAsync(x => x.Phone == "+79990001122", cancellationToken);
        if (customer is null)
        {
            customer = new Customer
            {
                Phone = "+79990001122",
                Name = "Иван Иванов",
                BonusBalance = 500m,
                CreatedAt = DateTime.UtcNow
            };

            _dbContext.Customers.Add(customer);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        var defaultOfferDescription = "Базовая скидка на весь чек";
        var defaultOffer = await _dbContext.Offers.FirstOrDefaultAsync(x => x.Name == "Скидка 10%" && string.IsNullOrEmpty(x.Code), cancellationToken);
        if (defaultOffer is null)
        {
            _dbContext.Offers.Add(new Offer
            {
                StatusType = "Active",
                Name = "Скидка 10%",
                Description = defaultOfferDescription,
                StartDate = DateTime.UtcNow.AddDays(-10),
                EndDate = DateTime.UtcNow.AddDays(10),
                DiscountType = "Percent",
                DiscountValue = 10m,
                BonusAccrualType = "Fixed",
                BonusValue = 20m,
                Applicability = "AllReceipt",
                MinReceiptAmount = 500m,
                CreatedAt = DateTime.UtcNow
            });
        }
        else if (string.IsNullOrWhiteSpace(defaultOffer.Description))
        {
            defaultOffer.Description = defaultOfferDescription;
        }

        var welcomeCouponDescription = "Персональный купон на скидку 100 рублей";
        var welcomeCoupon = await _dbContext.Offers.FirstOrDefaultAsync(x => x.Code == "WELCOME100", cancellationToken);
        if (welcomeCoupon is null)
        {
            _dbContext.Offers.Add(new Offer
            {
                StatusType = "Active",
                Code = "WELCOME100",
                OwnerCustomerId = customer.Id,
                Name = "Купон WELCOME100",
                Description = welcomeCouponDescription,
                StartDate = DateTime.UtcNow.AddDays(-5),
                EndDate = DateTime.UtcNow.AddDays(30),
                DiscountType = "Fixed",
                DiscountValue = 100m,
                BonusAccrualType = "Fixed",
                BonusValue = 0m,
                Applicability = "AllReceipt",
                MinReceiptAmount = 300m,
                CreatedAt = DateTime.UtcNow
            });
        }
        else if (string.IsNullOrWhiteSpace(welcomeCoupon.Description))
        {
            welcomeCoupon.Description = welcomeCouponDescription;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
