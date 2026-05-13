using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed class OffersApiClient : IOffersApiClient
{
    private readonly HttpClient _client;
    public OffersApiClient(HttpClient client) => _client = client;

    public async Task<IReadOnlyCollection<PersonalOfferModel>> GetActiveAsync(string phone, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync($"api/offers/active/{Uri.EscapeDataString(phone)}", cancellationToken)).ReadOrThrowAsync<List<PersonalOfferModel>>();
    }

    public async Task<IReadOnlyCollection<PersonalOfferModel>> GetCatalogAsync(string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync("api/offers/catalog", cancellationToken)).ReadOrThrowAsync<List<PersonalOfferModel>>();
    }

    public async Task<PersonalOfferModel> CreateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/offers", Payload(offer), cancellationToken)).ReadOrThrowAsync<PersonalOfferModel>();
    }

    public async Task<PersonalOfferModel> UpdateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PutAsJsonAsync($"api/offers/{offer.Id}", Payload(offer), cancellationToken)).ReadOrThrowAsync<PersonalOfferModel>();
    }

    public async Task ArchiveAsync(int id, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        _ = await (await _client.DeleteAsync($"api/offers/{id}", cancellationToken)).ReadOrThrowAsync<Dictionary<string, object>>();
    }

    private static object Payload(PersonalOfferModel offer)
        => new
        {
            statusType = offer.StatusType,
            code = offer.Code,
            ownerCustomerId = offer.OwnerCustomerId,
            ownerCustomerPhone = offer.OwnerCustomerPhone,
            name = offer.Name,
            description = offer.Description,
            startDate = offer.StartDate,
            endDate = offer.EndDate,
            discountType = offer.DiscountType,
            discountValue = offer.DiscountValue,
            bonusAccrualType = offer.BonusAccrualType,
            bonusValue = offer.BonusValue,
            applicability = offer.Applicability,
            targetProductId = offer.TargetProductId,
            targetCategoryId = offer.TargetCategoryId,
            minReceiptAmount = offer.MinReceiptAmount
        };
}
