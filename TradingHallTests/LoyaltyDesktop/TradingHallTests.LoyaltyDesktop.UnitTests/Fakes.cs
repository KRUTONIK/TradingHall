using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

internal sealed class FakeAuthApiClient : IAuthApiClient
{
    public Task<CashierLoginResultModel> LoginCashierAsync(string login, string password, CancellationToken cancellationToken)
        => Task.FromResult(new CashierLoginResultModel("desktop-token", DateTime.UtcNow.AddHours(1), login == "manager" ? "Manager" : "Cashier"));
}

internal sealed class InMemoryTokenStore : ITokenStore
{
    public SessionToken? Token { get; private set; }
    public Task SaveAsync(SessionToken token, CancellationToken cancellationToken) { Token = token; return Task.CompletedTask; }
    public Task<SessionToken?> LoadAsync(CancellationToken cancellationToken) => Task.FromResult(Token);
    public Task ClearAsync(CancellationToken cancellationToken) { Token = null; return Task.CompletedTask; }
}

internal sealed class FakeCustomersApiClient : ICustomersApiClient
{
    public CustomerCardModel Customer = new(1, "+79990001122", "Иван Иванов", 500m);
    public List<CustomerHistoryItemModel> History { get; } = new() { new(Guid.NewGuid(), 1, 101, "Redeem", -50m, 500m, 450m, "Purchase", "Списание бонусов", "cashier", "Cashier", DateTime.UtcNow), new(Guid.NewGuid(), 1, 101, "Accrual", 25m, 450m, 475m, "Purchase", "Начисление бонусов", "cashier", "Cashier", DateTime.UtcNow) };
    public List<OperationMessageModel> Messages { get; } = new();

    public Task<CustomerCardModel> RegisterAsync(string phone, string name, CancellationToken cancellationToken)
    {
        Customer = new CustomerCardModel(2, phone, name, 0m);
        return Task.FromResult(Customer);
    }

    public Task<CustomerCardModel> GetByPhoneAsync(string phone, string token, CancellationToken cancellationToken)
        => Task.FromResult(phone == Customer.Phone ? Customer : throw new InvalidOperationException("customer_not_found"));

    public Task<IReadOnlyCollection<CustomerHistoryItemModel>> GetHistoryAsync(string phone, string token, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<CustomerHistoryItemModel>>(History);

    public Task<OperationMessageModel> RequestPhoneChangeAsync(string oldPhone, string name, string newPhone, string token, CancellationToken cancellationToken)
    {
        var msg = new OperationMessageModel("CodeSent", newPhone, 300);
        Messages.Add(msg);
        return Task.FromResult(msg);
    }

    public Task<CustomerCardModel> ConfirmPhoneChangeAsync(string oldPhone, string name, string newPhone, string code, string token, CancellationToken cancellationToken)
    {
        Customer = Customer with { Phone = newPhone };
        return Task.FromResult(Customer);
    }

    public Task<TerminalInfoModel> GetTerminalInfoAsync(string phone, string token, CancellationToken cancellationToken)
        => Task.FromResult(new TerminalInfoModel(Customer.Name, Customer.Phone, Customer.BonusBalance, "Добро пожаловать"));

    public Task<CustomerCardModel> AdjustBalanceAsync(string phone, decimal delta, string reason, string token, CancellationToken cancellationToken)
    {
        Customer = Customer with { BonusBalance = Customer.BonusBalance + delta };
        return Task.FromResult(Customer);
    }
}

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

internal sealed class FakeReportsApiClient : IReportsApiClient
{
    public Task<IReadOnlyCollection<BuyerActivityReportRowModel>> GetBuyerActivityAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<BuyerActivityReportRowModel>>(new[] { new BuyerActivityReportRowModel(1, "Иван Иванов", "+79990001122", 475m, 3, 75m, 50m) });

    public Task<string> ExportBuyerActivityCsvAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
        => Task.FromResult("Id;Имя;Телефон;Баланс бонусов;Количество покупок;Начислено бонусов;Списано бонусов\n1;Иван Иванов;+79990001122;475;3;75;50\n");
}

internal sealed class FakeReferenceDataApiClient : IReferenceDataApiClient
{
    public Task<IReadOnlyCollection<ProductReferenceModel>> GetProductsAsync(string token, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<ProductReferenceModel>>(new[] { new ProductReferenceModel(1, "Молоко", 1, 95m), new ProductReferenceModel(2, "Сыр", 2, 320m) });

    public Task<IReadOnlyCollection<CategoryReferenceModel>> GetCategoriesAsync(string token, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<CategoryReferenceModel>>(new[] { new CategoryReferenceModel(1, "Молочная"), new CategoryReferenceModel(2, "Сыры") });
}

internal sealed class FakeSalesApiClient : ISalesApiClient
{
    public string ReceiptStatus { get; set; } = "Calculated";
    public Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, string machineName, string token, CancellationToken cancellationToken)
        => Task.FromResult(new EnsureWorkstationModel(workstationCode, $"queue.{workstationCode}", true));

    public Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, string token, CancellationToken cancellationToken)
    {
        var discount = 150m;
        var spent = request.RequestedBonuses;
        return Task.FromResult(new PurchaseLoyaltyResultModel(101, "Calculated", request.InitialAmount - discount - spent, spent, 25m, discount, new TerminalInfoModel("Иван Иванов", request.CustomerPhone, 500m, "Скидки применены"), null, new[] { 1, 2 }));
    }

    public Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, string token, CancellationToken cancellationToken)
        => Task.FromResult(new WorkflowOperationModel(receiptId, "Confirmed", "Покупка подтверждена.", new CouponModel("NEXT100", "Скидка 100 рублей", DateTime.UtcNow.AddDays(14))));

    public Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, string token, CancellationToken cancellationToken)
        => Task.FromResult(new WorkflowOperationModel(receiptId, "RolledBack", $"Откат выполнен: {reason}"));

    public Task<ReceiptStatusModel> GetReceiptAsync(int receiptId, string token, CancellationToken cancellationToken)
        => Task.FromResult(new ReceiptStatusModel(receiptId, ReceiptStatus, "POS-01", 1000m, 800m, 50m, "+79990001122", null, null));
}

internal sealed class FakeReceiptPrinterAdapter : IReceiptPrinterAdapter
{
    public CouponModel? LastCoupon { get; private set; }
    public Task PrintCouponAsync(CouponModel coupon, CancellationToken cancellationToken) { LastCoupon = coupon; return Task.CompletedTask; }
}

internal sealed class FakeTerminalDisplayAdapter : ITerminalDisplayAdapter
{
    public string LastText { get; private set; } = string.Empty;
    public void ShowCustomerSummary(string text) => LastText = text;
    public void ShowPurchasePreview(string text) => LastText = text;
    public void ShowSuccessMessage(string text) => LastText = text;
    public void Clear() => LastText = string.Empty;
}

internal sealed class FakePurchaseInboxFeed : IPurchaseInboxFeed
{
    public event EventHandler<PendingPurchaseReceivedEventArgs>? PurchaseReceived;
    public event EventHandler<InboxStatusChangedEventArgs>? StatusChanged;
    public bool Started { get; private set; }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        Started = true;
        StatusChanged?.Invoke(this, new InboxStatusChangedEventArgs("connected", true));
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Started = false;
        return Task.CompletedTask;
    }

    public void Publish(PendingPurchaseModel purchase)
        => PurchaseReceived?.Invoke(this, new PendingPurchaseReceivedEventArgs(purchase));

    public void Dispose() { }
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
