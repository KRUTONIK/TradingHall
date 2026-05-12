using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LoyaltyServer.Infrastructure.Concurrency;

public sealed class PostgresCustomerBalanceLock : ICustomerBalanceLock
{
    private const int LockNamespace = 708101;
    private readonly LoyaltyDbContext _dbContext;
    private readonly InProcessCustomerBalanceLockRegistry _fallbackRegistry;

    public PostgresCustomerBalanceLock(LoyaltyDbContext dbContext, InProcessCustomerBalanceLockRegistry fallbackRegistry)
    {
        _dbContext = dbContext;
        _fallbackRegistry = fallbackRegistry;
    }

    public async Task<IDisposable> AcquireAsync(int customerId, CancellationToken cancellationToken)
    {
        if (!_dbContext.Database.IsRelational())
        {
            return await _fallbackRegistry.AcquireAsync(customerId, cancellationToken);
        }

        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock({LockNamespace}, {customerId});",
            cancellationToken);

        return CustomerBalanceLockHandle.Noop;
    }
}
