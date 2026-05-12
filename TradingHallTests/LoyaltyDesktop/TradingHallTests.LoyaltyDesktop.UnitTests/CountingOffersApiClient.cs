using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

internal sealed class CountingOffersApiClient : IOffersApiClient
{
    public int CreateCalls { get; private set; }
    public int UpdateCalls { get; private set; }

    public Task<IReadOnlyCollection<PersonalOfferModel>> GetActiveAsync(string phone, string token, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<PersonalOfferModel>>(Array.Empty<PersonalOfferModel>());

    public Task<IReadOnlyCollection<PersonalOfferModel>> GetCatalogAsync(string token, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<PersonalOfferModel>>(Array.Empty<PersonalOfferModel>());

    public Task<PersonalOfferModel> CreateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken)
    {
        CreateCalls++;
        return Task.FromResult(offer with { Id = 1 });
    }

    public Task<PersonalOfferModel> UpdateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken)
    {
        UpdateCalls++;
        return Task.FromResult(offer);
    }

    public Task ArchiveAsync(int id, string token, CancellationToken cancellationToken) => Task.CompletedTask;
}
