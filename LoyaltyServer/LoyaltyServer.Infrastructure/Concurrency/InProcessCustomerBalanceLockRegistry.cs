using System.Collections.Concurrent;

namespace LoyaltyServer.Infrastructure.Concurrency;

public sealed class InProcessCustomerBalanceLockRegistry
{
    private readonly ConcurrentDictionary<int, SemaphoreSlim> _locks = new();

    public async Task<IDisposable> AcquireAsync(int customerId, CancellationToken cancellationToken)
    {
        var semaphore = _locks.GetOrAdd(customerId, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(cancellationToken);
        return new CustomerBalanceLockHandle(semaphore);
    }
}
