using System.Collections.Concurrent;
using LoyaltyServer.Application.Abstractions;

namespace LoyaltyServer.Infrastructure.Concurrency;

public sealed class InMemoryCustomerBalanceLock : ICustomerBalanceLock
{
    private readonly ConcurrentDictionary<int, SemaphoreSlim> _locks = new();

    public async Task<IDisposable> AcquireAsync(int customerId, CancellationToken cancellationToken)
    {
        var semaphore = _locks.GetOrAdd(customerId, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(cancellationToken);
        return new Releaser(semaphore);
    }

    private sealed class Releaser : IDisposable
    {
        private readonly SemaphoreSlim _semaphore;
        private bool _isDisposed;

        public Releaser(SemaphoreSlim semaphore) => _semaphore = semaphore;

        public void Dispose()
        {
            if (_isDisposed) return;
            _semaphore.Release();
            _isDisposed = true;
        }
    }
}
