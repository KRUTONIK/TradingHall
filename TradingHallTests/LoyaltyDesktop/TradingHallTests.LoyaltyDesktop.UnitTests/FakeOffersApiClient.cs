using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

internal sealed class FakeOffersApiClient : IOffersApiClient
{
    public List<PersonalOfferModel> Offers { get; } = new()
    {
        new(1, "Active", null, null, "Общая скидка 10%", "Общая", DateTime.UtcNow.Date, DateTime.UtcNow.Date.AddDays(10), "Percent", 10m, "Fixed", 20m, "AllReceipt", null, null, 500m)
    };

    public Task<IReadOnlyCollection<PersonalOfferModel>> GetActiveAsync(string phone, string token, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<PersonalOfferModel>>(Offers.ToList());

    public Task<IReadOnlyCollection<PersonalOfferModel>> GetCatalogAsync(string token, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<PersonalOfferModel>>(Offers.ToList());

    public Task<PersonalOfferModel> CreateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken)
    {
        var created = offer with { Id = Offers.Max(x => x.Id) + 1 };
        Offers.Add(created);
        return Task.FromResult(created);
    }

    public Task<PersonalOfferModel> UpdateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken)
    {
        var index = Offers.FindIndex(x => x.Id == offer.Id);
        Offers[index] = offer;
        return Task.FromResult(offer);
    }

    public Task ArchiveAsync(int id, string token, CancellationToken cancellationToken)
    {
        Offers.RemoveAll(x => x.Id == id);
        return Task.CompletedTask;
    }
}
