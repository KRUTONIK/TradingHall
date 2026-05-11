namespace LoyaltyServer.Application.Abstractions;

public interface ICustomerBalanceLock
{
    Task<IDisposable> AcquireAsync(int customerId, CancellationToken cancellationToken);
}
