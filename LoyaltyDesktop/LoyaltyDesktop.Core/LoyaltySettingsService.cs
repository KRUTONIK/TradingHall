using System.Globalization;
using System.Text;

namespace LoyaltyDesktop.Core;

public sealed class LoyaltySettingsService
{
    private readonly IOffersApiClient _offersApi;
    private readonly IReferenceDataApiClient _referenceApi;
    private readonly SessionContext _session;
    private readonly RoleAccessService _roleAccess;
    private readonly InputValidator _validator;

    public LoyaltySettingsService(IOffersApiClient offersApi, IReferenceDataApiClient referenceApi, SessionContext session, RoleAccessService roleAccess, InputValidator? validator = null)
    {
        _offersApi = offersApi;
        _referenceApi = referenceApi;
        _session = session;
        _roleAccess = roleAccess;
        _validator = validator ?? new InputValidator();
    }

    public Task<IReadOnlyCollection<PersonalOfferModel>> GetRulesAsync(string phone, CancellationToken ct)
    {
        _validator.ValidatePhone(phone);
        return _offersApi.GetActiveAsync(phone, Token(), ct);
    }

    public Task<IReadOnlyCollection<PersonalOfferModel>> GetCatalogAsync(CancellationToken ct)
    {
        EnsureRights();
        return _offersApi.GetCatalogAsync(Token(), ct);
    }

    public async Task<PersonalOfferModel> SaveOfferAsync(PersonalOfferModel offer, CancellationToken ct)
    {
        EnsureRights();
        _validator.ValidateOffer(offer);
        return offer.Id == 0
            ? await _offersApi.CreateAsync(offer, Token(), ct)
            : await _offersApi.UpdateAsync(offer, Token(), ct);
    }

    public async Task DeleteOfferAsync(int id, CancellationToken ct)
    {
        EnsureRights();
        if (id <= 0)
            throw new DesktopApiException("validation_failed", "Выберите корректную акцию или купон.");
        await _offersApi.ArchiveAsync(id, Token(), ct);
    }

    public Task<IReadOnlyCollection<ProductReferenceModel>> GetProductsAsync(CancellationToken ct)
        => _referenceApi.GetProductsAsync(Token(), ct);

    public Task<IReadOnlyCollection<CategoryReferenceModel>> GetCategoriesAsync(CancellationToken ct)
        => _referenceApi.GetCategoriesAsync(Token(), ct);

    private void EnsureRights()
    {
        if (!_roleAccess.CanEditPersonalOffers(_session.Role))
            throw new InvalidOperationException("Недостаточно прав для управления акциями и купонами.");
    }

    private string Token() => _session.CurrentToken?.AccessToken ?? throw new InvalidOperationException("Нет активной сессии.");
}
