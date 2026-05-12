using LoyaltyDesktop.Core;
using System.Text;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

internal sealed class DesktopOffersApi : IOffersApiClient
{
    private readonly List<PersonalOfferModel> _offers = new()
    {
        new(1, "Active", null, null, "Общая 10%", "для всех", DateTime.UtcNow.Date, DateTime.UtcNow.Date.AddDays(30), "Percent", 10m, "Fixed", 20m, "AllReceipt", null, null, 500m),
        new(2, "Active", null, 1, "Персональная 5%", "для Ивана", DateTime.UtcNow.Date, DateTime.UtcNow.Date.AddDays(30), "Percent", 5m, "Fixed", 5m, "AllReceipt", null, null, 300m)
    };

    public Task<IReadOnlyCollection<PersonalOfferModel>> GetActiveAsync(string phone, string token, CancellationToken cancellationToken)
    {
        var ownerId = phone == "+79990001122" || phone == "+79995550000" ? 1 : 0;
        return Task.FromResult<IReadOnlyCollection<PersonalOfferModel>>(_offers.Where(x => x.OwnerCustomerId is null || x.OwnerCustomerId == ownerId).ToList());
    }

    public Task<IReadOnlyCollection<PersonalOfferModel>> GetCatalogAsync(string token, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<PersonalOfferModel>>(_offers.ToList());

    public Task<PersonalOfferModel> CreateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken)
    {
        var created = offer with { Id = _offers.Max(x => x.Id) + 1 };
        _offers.Add(created);
        return Task.FromResult(created);
    }

    public Task<PersonalOfferModel> UpdateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken)
    {
        var index = _offers.FindIndex(x => x.Id == offer.Id);
        _offers[index] = offer;
        return Task.FromResult(offer);
    }

    public Task ArchiveAsync(int id, string token, CancellationToken cancellationToken)
    {
        _offers.RemoveAll(x => x.Id == id);
        return Task.CompletedTask;
    }

    public IReadOnlyCollection<PersonalOfferModel> ForPhone(string? phone)
        => _offers.Where(x => x.OwnerCustomerId is null || x.OwnerCustomerId == 1).ToList();
}
