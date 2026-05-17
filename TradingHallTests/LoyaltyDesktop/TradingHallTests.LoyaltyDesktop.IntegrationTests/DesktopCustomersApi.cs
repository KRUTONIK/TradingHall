using System.Text;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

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

    public Task<IReadOnlyCollection<CustomerHistoryItemModel>> GetHistoryAsync(string phone, string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        IEnumerable<CustomerHistoryItemModel> items = _history.TryGetValue(phone, out var stored) ? stored : Array.Empty<CustomerHistoryItemModel>();
        if (fromUtc.HasValue)
            items = items.Where(x => x.CreatedAt >= fromUtc.Value);
        if (toUtc.HasValue)
            items = items.Where(x => x.CreatedAt < toUtc.Value);
        return Task.FromResult<IReadOnlyCollection<CustomerHistoryItemModel>>(items.ToList());
    }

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
