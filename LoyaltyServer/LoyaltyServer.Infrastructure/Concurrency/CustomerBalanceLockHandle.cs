namespace LoyaltyServer.Infrastructure.Concurrency;

public sealed class CustomerBalanceLockHandle : IDisposable
{
    public static CustomerBalanceLockHandle Noop { get; } = new(null);

    private readonly SemaphoreSlim? _semaphore;
    private bool _isDisposed;

    public CustomerBalanceLockHandle(SemaphoreSlim? semaphore)
    {
        _semaphore = semaphore;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _semaphore?.Release();
        _isDisposed = true;
    }
}
