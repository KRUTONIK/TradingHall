using System.Globalization;
using System.Text;

namespace LoyaltyDesktop.Core;

public sealed class SessionContext
{
    public SessionToken? CurrentToken { get; private set; }
    public bool IsAuthenticated => CurrentToken is not null && CurrentToken.ExpiresAt > DateTime.UtcNow;
    public string Role => CurrentToken?.Role ?? string.Empty;
    public void Set(SessionToken token) => CurrentToken = token;
    public void Clear() => CurrentToken = null;
}

public sealed class RoleAccessService
{
    public bool CanOpenWorkTab(string role) => IsOneOf(role, "cashier", "manager");
    public bool CanOpenCustomerOperationsTab(string role) => IsOneOf(role, "cashier", "manager");
    public bool CanOpenSettingsTab(string role) => IsOneOf(role, "manager");
    public bool CanOpenReportsTab(string role) => IsOneOf(role, "manager");
    public bool CanEditPersonalOffers(string role) => IsOneOf(role, "manager");
    public bool CanExecuteManualOperations(string role) => IsOneOf(role, "manager");

    private static bool IsOneOf(string role, params string[] expected)
        => expected.Contains(role?.Trim() ?? string.Empty, StringComparer.OrdinalIgnoreCase);
}

public sealed class InputValidator
{
    public void ValidateLogin(string login, string password)
    {
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
            throw new DesktopApiException("validation_failed", "Логин и пароль обязательны.");
    }

    public void ValidatePhone(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            throw new DesktopApiException("validation_failed", "Телефон обязателен.");

        var trimmed = phone.Trim();
        if (trimmed.Length < 10 || trimmed.Length > 20)
            throw new DesktopApiException("validation_failed", "Телефон должен содержать от 10 до 20 символов.");

        for (var i = 0; i < trimmed.Length; i++)
        {
            var ch = trimmed[i];
            if (char.IsDigit(ch)) continue;
            if (ch == '+' && i == 0) continue;
            throw new DesktopApiException("validation_failed", "Телефон может содержать только цифры и знак + в начале.");
        }
    }

    public void ValidateCustomerRegistration(string phone, string name)
    {
        ValidatePhone(phone);
        if (string.IsNullOrWhiteSpace(name))
            throw new DesktopApiException("validation_failed", "Имя обязательно.");
    }

    public void ValidateCustomerRecovery(string oldPhone, string name, string newPhone)
    {
        ValidatePhone(oldPhone);
        ValidatePhone(newPhone);
        if (string.IsNullOrWhiteSpace(name))
            throw new DesktopApiException("validation_failed", "Имя обязательно.");
    }

    public void ValidateConfirmationCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DesktopApiException("validation_failed", "Код подтверждения обязателен.");
    }

    public void ValidateLoyaltyCalculation(string deviceCode, decimal initialAmount, decimal requestedBonuses, IReadOnlyCollection<PurchaseItemInput> items)
    {
        if (string.IsNullOrWhiteSpace(deviceCode))
            throw new DesktopApiException("validation_failed", "Нужно указать код устройства.");
        if (initialAmount <= 0)
            throw new DesktopApiException("validation_failed", "Сумма чека должна быть больше нуля.");
        if (requestedBonuses < 0)
            throw new DesktopApiException("validation_failed", "Количество бонусов к списанию не может быть отрицательным.");
        if (items.Count == 0)
            throw new DesktopApiException("validation_failed", "В чеке должна быть хотя бы одна позиция.");
        if (items.Any(x => x.ProductId <= 0 || x.Quantity <= 0 || x.Price <= 0 || x.CategoryId is <= 0))
            throw new DesktopApiException("validation_failed", "Товар, количество, цена и категория должны иметь корректные значения.");

        var itemsTotal = items.Sum(x => x.Total);
        if (Math.Abs(itemsTotal - initialAmount) > 0.01m)
            throw new DesktopApiException("validation_failed", "Сумма чека не совпадает с суммой товарных позиций.");
    }

    public void ValidateManualOperation(string phone, decimal delta, string reason)
    {
        ValidatePhone(phone);
        if (delta == 0)
            throw new DesktopApiException("validation_failed", "Изменение бонусного баланса не может быть нулевым.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new DesktopApiException("validation_failed", "Нужно указать причину ручной операции.");
    }

    public void ValidateOffer(PersonalOfferModel offer)
    {
        if (string.IsNullOrWhiteSpace(offer.Name))
            throw new DesktopApiException("validation_failed", "Название акции или купона обязательно.");
        if (offer.EndDate <= offer.StartDate)
            throw new DesktopApiException("validation_failed", "Дата окончания должна быть позже даты начала.");
        ValidateType(offer.StatusType, "Статус", "Active", "Archived");
        ValidateType(offer.DiscountType, "Тип скидки", "Fixed", "Percent");
        ValidateType(offer.BonusAccrualType, "Тип бонусов", "Fixed", "Percent");
        ValidateType(offer.Applicability, "Применимость", "AllReceipt", "Product", "Category");
        ValidateValue(offer.DiscountType, offer.DiscountValue, "Скидка");
        ValidateValue(offer.BonusAccrualType, offer.BonusValue, "Бонусы");
        if (offer.MinReceiptAmount < 0) throw new DesktopApiException("validation_failed", "Минимальная сумма чека не может быть отрицательной.");

        var isCoupon = !string.IsNullOrWhiteSpace(offer.Code)
                       || offer.OwnerCustomerId.HasValue
                       || !string.IsNullOrWhiteSpace(offer.OwnerCustomerPhone);
        if (isCoupon)
        {
            if (string.IsNullOrWhiteSpace(offer.Code))
                throw new DesktopApiException("validation_failed", "Для купона нужно указать промокод.");
            if (!offer.OwnerCustomerId.HasValue && string.IsNullOrWhiteSpace(offer.OwnerCustomerPhone))
                throw new DesktopApiException("validation_failed", "Для купона нужно указать телефон покупателя.");
            if (offer.OwnerCustomerId is <= 0)
                throw new DesktopApiException("validation_failed", "Идентификатор покупателя должен быть положительным.");
            if (!string.IsNullOrWhiteSpace(offer.OwnerCustomerPhone))
                ValidatePhone(offer.OwnerCustomerPhone);
        }

        if (offer.Applicability == "Product" && offer.TargetProductId is null or <= 0) throw new DesktopApiException("validation_failed", "Для предложения на товар выберите товар.");
        if (offer.Applicability == "Category" && offer.TargetCategoryId is null or <= 0) throw new DesktopApiException("validation_failed", "Для предложения на категорию выберите категорию.");
    }

    public void ValidateReportPeriod(DateTime from, DateTime to)
    {
        if (to < from)
            throw new DesktopApiException("validation_failed", "Дата окончания периода не может быть раньше даты начала.");
    }

    private static void ValidateType(string value, string caption, params string[] allowed)
    {
        if (!allowed.Contains(value, StringComparer.OrdinalIgnoreCase))
            throw new DesktopApiException("validation_failed", $"{caption}: допустимые значения — {string.Join(", ", allowed)}.");
    }

    private static void ValidateValue(string type, decimal value, string caption)
    {
        if (type == "Percent" && (value < 0 || value > 100))
            throw new DesktopApiException("validation_failed", $"{caption} в процентах должен быть от 0 до 100.");
        if (type != "Percent" && value < 0)
            throw new DesktopApiException("validation_failed", $"{caption} не может быть отрицательным.");
    }
}

public sealed class PurchaseOperationCoordinator
{
    public bool IsWorkstationReady { get; private set; }
    public PendingPurchaseModel? CurrentPurchase { get; private set; }
    public CustomerCardModel? SelectedCustomer { get; private set; }

    public bool CanSearchCustomer => IsWorkstationReady;
    public bool CanOpenHistory => SelectedCustomer is not null;
    public bool CanExecuteManualOperations => SelectedCustomer is not null;
    public bool CanCalculate => IsWorkstationReady && CurrentPurchase is not null && SelectedCustomer is not null;
    public bool CanFinalize => IsWorkstationReady && CurrentPurchase is not null && SelectedCustomer is not null;

    public void SetWorkstationReady(bool ready) => IsWorkstationReady = ready;
    public void AttachPurchase(PendingPurchaseModel purchase) => CurrentPurchase = purchase;
    public void SelectCustomer(CustomerCardModel? customer) => SelectedCustomer = customer;
    public void ClearCustomer() => SelectedCustomer = null;
    public void ClearPurchase() => CurrentPurchase = null;
    public void ResetWorkflowState() => CurrentPurchase = null;
}

public sealed class AuthenticationService
{
    private readonly IAuthApiClient _authApiClient;
    private readonly SessionContext _sessionContext;
    private readonly ITokenStore _tokenStore;
    private readonly InputValidator _validator;

    public AuthenticationService(IAuthApiClient authApiClient, SessionContext sessionContext, ITokenStore tokenStore, InputValidator validator)
    {
        _authApiClient = authApiClient;
        _sessionContext = sessionContext;
        _tokenStore = tokenStore;
        _validator = validator;
    }

    public async Task<CashierProfileModel> LoginAsync(string login, string password, CancellationToken ct)
    {
        _validator.ValidateLogin(login, password);
        var token = await _authApiClient.LoginCashierAsync(login, password, ct);
        var session = new SessionToken(token.AccessToken, token.ExpiresAt, token.Role, login)
        {
            ActorId = token.ActorId,
            DisplayName = token.DisplayName
        };
        _sessionContext.Set(session);
        await _tokenStore.SaveAsync(session, ct);
        return new CashierProfileModel(login, token.Role, token.ExpiresAt, token.ActorId, token.DisplayName);
    }

    public async Task LogoutAsync(CancellationToken ct)
    {
        _sessionContext.Clear();
        await _tokenStore.ClearAsync(ct);
    }

    public async Task<bool> TryRestoreSessionAsync(CancellationToken ct)
    {
        var token = await _tokenStore.LoadAsync(ct);
        if (token is null || token.ExpiresAt <= DateTime.UtcNow)
            return false;

        _sessionContext.Set(token);
        return true;
    }
}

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
    {
        _validator.ValidatePhone(phone);
        return _customersApi.GetHistoryAsync(phone, Token(), ct);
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

public sealed class PurchaseWorkflowService
{
    private readonly ISalesApiClient _salesApi;
    private readonly IReceiptPrinterAdapter _printer;
    private readonly DesktopClientOptions _options;
    private readonly SessionContext _session;
    private readonly InputValidator _validator;

    public PurchaseWorkflowService(ISalesApiClient salesApi, IReceiptPrinterAdapter printer, DesktopClientOptions options, SessionContext session, InputValidator validator)
    {
        _salesApi = salesApi;
        _printer = printer;
        _options = options;
        _session = session;
        _validator = validator;
    }

    public Task<EnsureWorkstationModel> EnsureWorkstationAsync(CancellationToken ct)
        => _salesApi.EnsureWorkstationAsync(_options.WorkstationCode, _options.MachineName, Token(), ct);

    public Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, CancellationToken ct)
        => _salesApi.EnsureWorkstationAsync(workstationCode, _options.MachineName, Token(), ct);

    public Task<PurchaseLoyaltyResultModel> CalculatePurchaseAsync(string deviceCode, string? customerPhone, decimal initialAmount, string? couponCode, decimal requestedBonuses, IReadOnlyCollection<PurchaseItemInput> items, CancellationToken ct)
    {
        _validator.ValidateLoyaltyCalculation(deviceCode, initialAmount, requestedBonuses, items);
        return _salesApi.CalculateAsync(new CalculatePurchaseRequestModel(deviceCode, customerPhone, initialAmount, couponCode, requestedBonuses, _options.WorkstationCode, items), Token(), ct);
    }

    public Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, CancellationToken ct)
    {
        _validator.ValidateLoyaltyCalculation(request.DeviceCode, request.InitialAmount, request.RequestedBonuses, request.Items);
        return _salesApi.CalculateAsync(request, Token(), ct);
    }

    public async Task<WorkflowOperationModel> ConfirmPurchaseAsync(int receiptId, CancellationToken ct)
    {
        var result = await _salesApi.ConfirmAsync(receiptId, _options.WorkstationCode, Token(), ct);
        if (result.CouponsToPrint.Count > 0)
            await _printer.PrintCouponsAsync(result.CouponsToPrint, ct);
        return result;
    }

    public Task<ReceiptStatusModel> GetReceiptStatusAsync(int receiptId, CancellationToken ct)
        => _salesApi.GetReceiptAsync(receiptId, Token(), ct);

    public async Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, CancellationToken ct)
    {
        var result = await _salesApi.ConfirmAsync(receiptId, workstationCode, Token(), ct);
        if (result.CouponsToPrint.Count > 0)
            await _printer.PrintCouponsAsync(result.CouponsToPrint, ct);
        return result;
    }

    public Task<WorkflowOperationModel> CancelPurchaseAsync(int receiptId, string reason, CancellationToken ct)
        => _salesApi.RollbackAsync(receiptId, _options.WorkstationCode, reason, Token(), ct);

    public Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, CancellationToken ct)
        => _salesApi.RollbackAsync(receiptId, workstationCode, reason, Token(), ct);

    private string Token() => _session.CurrentToken?.AccessToken ?? throw new InvalidOperationException("Нет активной сессии.");
}

public sealed class DeviceNotificationService
{
    private readonly ITerminalDisplayAdapter _adapter;

    public DeviceNotificationService(ITerminalDisplayAdapter adapter) => _adapter = adapter;

    public string ShowCustomerSummary(CustomerCardModel customer)
    {
        var text = $"{customer.Name} ({customer.Phone}) — бонусов: {customer.BonusBalance:0.##}";
        _adapter.ShowCustomerSummary(text);
        return text;
    }

    public string ShowCustomerSummary(TerminalInfoModel info)
    {
        var text = $"{info.CustomerName} ({info.CustomerPhone}) — бонусов: {info.BonusBalance:0.##}. {info.Message}";
        _adapter.ShowCustomerSummary(text);
        return text;
    }

    public string ShowPurchasePreview(PurchaseLoyaltyResultModel result)
    {
        var text = $"Итог: {result.FinalAmount:0.##}; Списано: {result.SpentBonuses:0.##}; Начислится: {result.EarnedBonuses:0.##}; Скидка: {result.DiscountAmount:0.##}";
        _adapter.ShowPurchasePreview(text);
        return text;
    }

    public string ShowPurchasePreview(TerminalInfoModel info, decimal finalAmount, decimal discountAmount)
    {
        var text = $"{info.Message}. Итог к оплате: {finalAmount:0.##}. Скидка: {discountAmount:0.##}. Баланс: {info.BonusBalance:0.##}";
        _adapter.ShowPurchasePreview(text);
        return text;
    }

    public string ShowSuccessMessage(string message)
    {
        _adapter.ShowSuccessMessage(message);
        return message;
    }

    public void ClearTerminal() => _adapter.Clear();
}

public sealed class ReportsService
{
    private readonly IReportsApiClient _reportsApi;
    private readonly SessionContext _session;

    public ReportsService(IReportsApiClient reportsApi, SessionContext session)
    {
        _reportsApi = reportsApi;
        _session = session;
    }

    public Task<IReadOnlyCollection<BuyerActivityReportRowModel>> BuildBuyerActivityReportAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken ct)
        => _reportsApi.GetBuyerActivityAsync(Token(), fromUtc, toUtc, ct);

    public Task<IReadOnlyCollection<BuyerActivityReportRowModel>> GetBuyerActivityAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken ct)
        => BuildBuyerActivityReportAsync(fromUtc, toUtc, ct);

    public Task<string> ExportCsvAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken ct)
        => _reportsApi.ExportBuyerActivityCsvAsync(Token(), fromUtc, toUtc, ct);

    private string Token() => _session.CurrentToken?.AccessToken ?? throw new InvalidOperationException("Нет активной сессии.");
}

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
