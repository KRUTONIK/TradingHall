using LoyaltyDesktop.Core;
using System.Text;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

internal sealed class DesktopFakeEnvironment
{
    private readonly DesktopCustomersApi _customersApi = new();
    private readonly DesktopOffersApi _offersApi = new();
    private readonly DesktopSalesApi _salesApi;
    private readonly DesktopTokenStore _tokenStore = new();

    public DesktopFakeEnvironment()
    {
        _salesApi = new DesktopSalesApi(_customersApi, _offersApi);
        Session = new SessionContext();
        Auth = new AuthenticationService(new DesktopAuthApi(), Session, _tokenStore, new InputValidator());
        RoleAccess = new RoleAccessService();
        CustomerCards = new CustomerCardService(_customersApi, _offersApi, Session, new InputValidator());
        PurchaseWorkflow = new PurchaseWorkflowService(_salesApi, Printer, new DesktopClientOptions(), Session, new InputValidator());
        DeviceNotifications = new DeviceNotificationService(Terminal);
        Reports = new ReportsService(new DesktopReportsApi(_customersApi), Session);
        LoyaltySettings = new LoyaltySettingsService(_offersApi, new DesktopReferenceApi(), Session, RoleAccess);
        PurchaseInbox = new FakePurchaseInboxFeed();
        OperationCoordinator = new PurchaseOperationCoordinator();
    }

    public SessionContext Session { get; }
    public AuthenticationService Auth { get; }
    public RoleAccessService RoleAccess { get; }
    public CustomerCardService CustomerCards { get; }
    public PurchaseWorkflowService PurchaseWorkflow { get; }
    public DeviceNotificationService DeviceNotifications { get; }
    public ReportsService Reports { get; }
    public LoyaltySettingsService LoyaltySettings { get; }
    public DesktopPrinter Printer { get; } = new();
    public DesktopTerminal Terminal { get; } = new();
    public FakePurchaseInboxFeed PurchaseInbox { get; }
    public PurchaseOperationCoordinator OperationCoordinator { get; }
}

internal sealed class DesktopAuthApi : IAuthApiClient
{
    public Task<CashierLoginResultModel> LoginCashierAsync(string login, string password, CancellationToken cancellationToken)
        => Task.FromResult(new CashierLoginResultModel("desktop-flow-token", DateTime.UtcNow.AddHours(1), login == "manager" ? "Manager" : "Cashier"));
}

internal sealed class DesktopCustomersApi : ICustomersApiClient
{
    private readonly List<CustomerCardModel> _customers = new() { new CustomerCardModel(1, "+79990001122", "Иван Иванов", 500m) };
    private readonly Dictionary<string, List<CustomerHistoryItemModel>> _history = new();
    private readonly Dictionary<string, string> _codes = new();

    public Task<CustomerCardModel> RegisterAsync(string phone, string name, CancellationToken cancellationToken)
    {
        var customer = new CustomerCardModel(_customers.Max(x => x.Id) + 1, phone, name, 0m);
        _customers.Add(customer);
        return Task.FromResult(customer);
    }

    public Task<CustomerCardModel> GetByPhoneAsync(string phone, string token, CancellationToken cancellationToken)
        => Task.FromResult(_customers.SingleOrDefault(x => x.Phone == phone) ?? throw new InvalidOperationException("customer_not_found"));

    public Task<IReadOnlyCollection<CustomerHistoryItemModel>> GetHistoryAsync(string phone, string token, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<CustomerHistoryItemModel>>(_history.TryGetValue(phone, out var items) ? items : Array.Empty<CustomerHistoryItemModel>());

    public Task<OperationMessageModel> RequestPhoneChangeAsync(string oldPhone, string name, string newPhone, string token, CancellationToken cancellationToken)
    {
        _codes[newPhone] = "123456";
        return Task.FromResult(new OperationMessageModel("CodeSent", newPhone, 300));
    }

    public Task<CustomerCardModel> ConfirmPhoneChangeAsync(string oldPhone, string name, string newPhone, string code, string token, CancellationToken cancellationToken)
    {
        if (!_codes.TryGetValue(newPhone, out var expected) || expected != code)
            throw new InvalidOperationException("invalid_code");
        var index = _customers.FindIndex(x => x.Phone == oldPhone);
        var updated = _customers[index] with { Phone = newPhone };
        _customers[index] = updated;
        return Task.FromResult(updated);
    }

    public Task<TerminalInfoModel> GetTerminalInfoAsync(string phone, string token, CancellationToken cancellationToken)
    {
        var customer = _customers.Single(x => x.Phone == phone);
        return Task.FromResult(new TerminalInfoModel(customer.Name, customer.Phone, customer.BonusBalance, "Доступны бонусы и скидки"));
    }

    public Task<CustomerCardModel> AdjustBalanceAsync(string phone, decimal delta, string reason, string token, CancellationToken cancellationToken)
    {
        var index = _customers.FindIndex(x => x.Phone == phone);
        var current = _customers[index];
        var updated = current with { BonusBalance = current.BonusBalance + delta };
        _customers[index] = updated;
        if (!_history.ContainsKey(phone)) _history[phone] = new List<CustomerHistoryItemModel>();
        _history[phone].Add(new CustomerHistoryItemModel(Guid.NewGuid(), current.Id, null, delta >= 0 ? "ManualAccrual" : "ManualRedeem", delta, current.BonusBalance, updated.BonusBalance, "ManualAdjustment", reason, "manager", "Manager", DateTime.UtcNow));
        return Task.FromResult(updated);
    }

    public void ApplyPurchase(string phone, decimal spent, decimal earned, int? couponId)
    {
        var index = _customers.FindIndex(x => x.Phone == phone);
        var current = _customers[index];
        if (!_history.ContainsKey(phone)) _history[phone] = new List<CustomerHistoryItemModel>();

        var balance = current.BonusBalance;
        if (spent > 0)
        {
            var after = balance - spent;
            _history[phone].Add(new CustomerHistoryItemModel(Guid.NewGuid(), current.Id, 501, "Redeem", -spent, balance, after, "Purchase", "Списание бонусов при покупке", "cashier", "Cashier", DateTime.UtcNow));
            balance = after;
        }

        if (earned > 0)
        {
            var after = balance + earned;
            _history[phone].Add(new CustomerHistoryItemModel(Guid.NewGuid(), current.Id, 501, "Accrual", earned, balance, after, "Purchase", "Начисление бонусов за покупку", "cashier", "Cashier", DateTime.UtcNow));
            balance = after;
        }

        _customers[index] = current with { BonusBalance = balance };
    }
}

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

internal sealed class DesktopReportsApi(DesktopCustomersApi customersApi) : IReportsApiClient
{
    public async Task<IReadOnlyCollection<BuyerActivityReportRowModel>> GetBuyerActivityAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        var customer = await customersApi.GetByPhoneAsync("+79990001122", token, cancellationToken);
        var history = await customersApi.GetHistoryAsync(customer.Phone, token, cancellationToken);
        if (fromUtc.HasValue) history = history.Where(x => x.CreatedAt >= fromUtc.Value).ToList();
        if (toUtc.HasValue) history = history.Where(x => x.CreatedAt < toUtc.Value).ToList();
        return new[]
        {
            new BuyerActivityReportRowModel(
                customer.Id,
                customer.Name,
                customer.Phone,
                customer.BonusBalance,
                history.Select(x => x.PurchaseId).Where(x => x.HasValue).Distinct().Count(),
                history.Where(x => x.Amount > 0).Sum(x => x.Amount),
                history.Where(x => x.Amount < 0).Sum(x => -x.Amount))
        };
    }

    public async Task<string> ExportBuyerActivityCsvAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        var rows = await GetBuyerActivityAsync(token, fromUtc, toUtc, cancellationToken);
        var builder = new StringBuilder();
        builder.AppendLine("Id;Имя;Телефон;Баланс бонусов;Количество покупок;Начислено бонусов;Списано бонусов");
        foreach (var row in rows)
            builder.AppendLine($"{row.Id};{row.Name};{row.Phone};{row.BonusBalance};{row.PurchasesCount};{row.EarnedBonuses};{row.SpentBonuses}");
        return builder.ToString();
    }
}

internal sealed class DesktopReferenceApi : IReferenceDataApiClient
{
    public Task<IReadOnlyCollection<ProductReferenceModel>> GetProductsAsync(string token, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<ProductReferenceModel>>(new[] { new ProductReferenceModel(1, "Молоко", 1, 95m), new ProductReferenceModel(2, "Сыр", 2, 320m) });

    public Task<IReadOnlyCollection<CategoryReferenceModel>> GetCategoriesAsync(string token, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<CategoryReferenceModel>>(new[] { new CategoryReferenceModel(1, "Молочная"), new CategoryReferenceModel(2, "Сыры") });
}

internal sealed class DesktopSalesApi(DesktopCustomersApi customersApi, DesktopOffersApi offersApi) : ISalesApiClient
{
    private PurchaseLoyaltyResultModel? _lastResult;
    private string _status = "New";

    public Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, string machineName, string token, CancellationToken cancellationToken)
        => Task.FromResult(new EnsureWorkstationModel(workstationCode, $"queue.{workstationCode}", true));

    public Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, string token, CancellationToken cancellationToken)
    {
        var offers = offersApi.ForPhone(request.CustomerPhone);
        var discount = 0m;
        foreach (var offer in offers.Where(x => request.InitialAmount >= x.MinReceiptAmount))
        {
            var baseAmount = request.InitialAmount;
            discount += offer.DiscountType == "Percent" ? Math.Round(baseAmount * offer.DiscountValue / 100m, 2) : Math.Min(baseAmount, offer.DiscountValue);
        }
        discount = Math.Min(discount, request.InitialAmount);
        var earned = offers.Where(x => request.InitialAmount >= x.MinReceiptAmount).Sum(x => x.BonusAccrualType == "Percent" ? Math.Round(request.InitialAmount * x.BonusValue / 100m, 2) : x.BonusValue);
        var spent = Math.Min(request.RequestedBonuses, Math.Max(0m, request.InitialAmount - discount));
        _status = "Calculated";
        _lastResult = new PurchaseLoyaltyResultModel(501, "Calculated", request.InitialAmount - discount - spent, spent, earned, discount, new TerminalInfoModel("Иван Иванов", request.CustomerPhone, 500m, "Скидки применены"), null, offers.Select(x => x.Id).ToArray());
        return Task.FromResult(_lastResult);
    }

    public Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, string token, CancellationToken cancellationToken)
    {
        if (_lastResult is null) throw new InvalidOperationException("not_calculated");
        _status = "Confirmed";
        customersApi.ApplyPurchase("+79990001122", _lastResult.SpentBonuses, _lastResult.EarnedBonuses, 1);
        return Task.FromResult(new WorkflowOperationModel(receiptId, "Confirmed", "Покупка подтверждена.", new CouponModel("NEXT100", "Скидка 100 на следующую покупку", DateTime.UtcNow.AddDays(14))));
    }

    public Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, string token, CancellationToken cancellationToken)
    {
        _status = "RolledBack";
        return Task.FromResult(new WorkflowOperationModel(receiptId, "RolledBack", $"Операция отменена: {reason}"));
    }

    public Task<ReceiptStatusModel> GetReceiptAsync(int receiptId, string token, CancellationToken cancellationToken)
        => Task.FromResult(new ReceiptStatusModel(receiptId, _status, "POS-01", 1000m, _lastResult?.FinalAmount ?? 1000m, _lastResult?.SpentBonuses ?? 0m, "+79990001122", null, null));
}

internal sealed class DesktopTokenStore : ITokenStore
{
    private SessionToken? _token;
    public Task SaveAsync(SessionToken token, CancellationToken cancellationToken) { _token = token; return Task.CompletedTask; }
    public Task<SessionToken?> LoadAsync(CancellationToken cancellationToken) => Task.FromResult(_token);
    public Task ClearAsync(CancellationToken cancellationToken) { _token = null; return Task.CompletedTask; }
}

internal sealed class DesktopPrinter : IReceiptPrinterAdapter
{
    public CouponModel? LastCoupon { get; private set; }
    public Task PrintCouponAsync(CouponModel coupon, CancellationToken cancellationToken) { LastCoupon = coupon; return Task.CompletedTask; }
}

internal sealed class DesktopTerminal : ITerminalDisplayAdapter
{
    public string LastText { get; private set; } = string.Empty;
    public void ShowCustomerSummary(string text) => LastText = text;
    public void ShowPurchasePreview(string text) => LastText = text;
    public void ShowSuccessMessage(string text) => LastText = text;
    public void Clear() => LastText = string.Empty;
}
