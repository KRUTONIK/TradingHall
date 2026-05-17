
namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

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

    public Task<IReadOnlyCollection<CustomerHistoryItemModel>> GetHistoryAsync(string phone, string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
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
