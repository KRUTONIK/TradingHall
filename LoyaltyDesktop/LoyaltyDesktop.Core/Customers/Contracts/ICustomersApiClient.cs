namespace LoyaltyDesktop.Core.Customers.Contracts;

public interface ICustomersApiClient
{
    Task<CustomerCardModel> RegisterAsync(string phone, string name, CancellationToken cancellationToken);
    Task<CustomerCardModel> GetByPhoneAsync(string phone, string token, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<CustomerHistoryItemModel>> GetHistoryAsync(string phone, string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken);
    Task<OperationMessageModel> RequestPhoneChangeAsync(string oldPhone, string name, string newPhone, string token, CancellationToken cancellationToken);
    Task<CustomerCardModel> ConfirmPhoneChangeAsync(string oldPhone, string name, string newPhone, string code, string token, CancellationToken cancellationToken);
    Task<TerminalInfoModel> GetTerminalInfoAsync(string phone, string token, CancellationToken cancellationToken);
    Task<CustomerCardModel> AdjustBalanceAsync(string phone, decimal delta, string reason, string token, CancellationToken cancellationToken);
}
