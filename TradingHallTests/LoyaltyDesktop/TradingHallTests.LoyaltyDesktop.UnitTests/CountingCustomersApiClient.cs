using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

internal sealed class CountingCustomersApiClient : ICustomersApiClient
{
    public int GetByPhoneCalls { get; private set; }
    public int AdjustCalls { get; private set; }
    private CustomerCardModel _customer = new(1, "+79990001122", "Иван", 500m);

    public Task<CustomerCardModel> RegisterAsync(string phone, string name, CancellationToken cancellationToken)
        => Task.FromResult(new CustomerCardModel(2, phone, name, 0m));

    public Task<CustomerCardModel> GetByPhoneAsync(string phone, string token, CancellationToken cancellationToken)
    {
        GetByPhoneCalls++;
        return Task.FromResult(_customer);
    }

    public Task<IReadOnlyCollection<CustomerHistoryItemModel>> GetHistoryAsync(string phone, string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<CustomerHistoryItemModel>>(Array.Empty<CustomerHistoryItemModel>());

    public Task<OperationMessageModel> RequestPhoneChangeAsync(string oldPhone, string name, string newPhone, string token, CancellationToken cancellationToken)
        => Task.FromResult(new OperationMessageModel("code_sent", newPhone, 300));

    public Task<CustomerCardModel> ConfirmPhoneChangeAsync(string oldPhone, string name, string newPhone, string code, string token, CancellationToken cancellationToken)
        => Task.FromResult(_customer with { Phone = newPhone });

    public Task<TerminalInfoModel> GetTerminalInfoAsync(string phone, string token, CancellationToken cancellationToken)
        => Task.FromResult(new TerminalInfoModel(_customer.Name, _customer.Phone, _customer.BonusBalance, "OK"));

    public Task<CustomerCardModel> AdjustBalanceAsync(string phone, decimal delta, string reason, string token, CancellationToken cancellationToken)
    {
        AdjustCalls++;
        _customer = _customer with { BonusBalance = _customer.BonusBalance + delta };
        return Task.FromResult(_customer);
    }
}
