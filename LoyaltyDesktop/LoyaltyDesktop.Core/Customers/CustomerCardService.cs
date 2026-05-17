
namespace LoyaltyDesktop.Core.Customers;

public sealed class CustomerCardService
{
    private readonly ICustomersApiClient _customersApi;
    private readonly IOffersApiClient _offersApi;
    private readonly SessionContext _session;
    private readonly InputValidator _validator;

    public CustomerCardService(ICustomersApiClient customersApi, IOffersApiClient offersApi, SessionContext session, InputValidator validator)
    {
        _customersApi = customersApi;
        _offersApi = offersApi;
        _session = session;
        _validator = validator;
    }

    public Task<CustomerCardModel> RegisterAsync(string phone, string name, CancellationToken ct)
    {
        _validator.ValidateCustomerRegistration(phone, name);
        return _customersApi.RegisterAsync(phone, name, ct);
    }

    public Task<CustomerCardModel> SearchByPhoneAsync(string phone, CancellationToken ct)
    {
        _validator.ValidatePhone(phone);
        return _customersApi.GetByPhoneAsync(phone, Token(), ct);
    }

    public Task<CustomerCardModel> SearchAsync(string phone, CancellationToken ct)
        => SearchByPhoneAsync(phone, ct);

    public Task<IReadOnlyCollection<CustomerHistoryItemModel>> GetHistoryAsync(string phone, CancellationToken ct)
        => GetHistoryAsync(phone, null, null, ct);

    public Task<IReadOnlyCollection<CustomerHistoryItemModel>> GetHistoryAsync(string phone, DateTime? fromUtc, DateTime? toUtc, CancellationToken ct)
    {
        _validator.ValidatePhone(phone);
        if (fromUtc.HasValue && toUtc.HasValue)
            _validator.ValidateHistoryPeriod(fromUtc.Value, toUtc.Value);
        return _customersApi.GetHistoryAsync(phone, Token(), fromUtc, toUtc, ct);
    }

    public Task<TerminalInfoModel> GetTerminalInfoAsync(string phone, CancellationToken ct)
    {
        _validator.ValidatePhone(phone);
        return _customersApi.GetTerminalInfoAsync(phone, Token(), ct);
    }

    public Task<IReadOnlyCollection<PersonalOfferModel>> GetCouponsAsync(string phone, CancellationToken ct)
    {
        _validator.ValidatePhone(phone);
        return _offersApi.GetActiveAsync(phone, Token(), ct);
    }

    public Task<OperationMessageModel> RequestRecoveryAsync(string oldPhone, string name, string newPhone, CancellationToken ct)
    {
        _validator.ValidateCustomerRecovery(oldPhone, name, newPhone);
        return _customersApi.RequestPhoneChangeAsync(oldPhone, name, newPhone, Token(), ct);
    }

    public Task<CustomerCardModel> ConfirmRecoveryAsync(string oldPhone, string name, string newPhone, string code, CancellationToken ct)
    {
        _validator.ValidateCustomerRecovery(oldPhone, name, newPhone);
        _validator.ValidateConfirmationCode(code);
        return _customersApi.ConfirmPhoneChangeAsync(oldPhone, name, newPhone, code, Token(), ct);
    }

    public Task<CustomerCardModel> AdjustBalanceAsync(string phone, decimal delta, string reason, CancellationToken ct)
    {
        _validator.ValidateManualOperation(phone, delta, reason);
        return _customersApi.AdjustBalanceAsync(phone, delta, reason, Token(), ct);
    }

    private string Token() => _session.CurrentToken?.AccessToken ?? throw new InvalidOperationException("Нет активной сессии.");
}
