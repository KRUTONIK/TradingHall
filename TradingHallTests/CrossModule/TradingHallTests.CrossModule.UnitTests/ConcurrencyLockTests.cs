using LoyaltyServer.Infrastructure.Concurrency;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class ConcurrencyLockTests
{
    [Fact]
    public async Task Customer_balance_lock_should_serialize_same_customer_operations_for_inmemory_test_provider()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var customerLock = new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry());
        using var first = await customerLock.AcquireAsync(1, CancellationToken.None);
        var secondAcquired = false;
        var secondTask = Task.Run(async () =>
        {
            using var second = await customerLock.AcquireAsync(1, CancellationToken.None);
            secondAcquired = true;
        });

        await Task.Delay(50);
        Assert.False(secondAcquired);

        first.Dispose();
        await secondTask.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(secondAcquired);
    }

    [Fact]
    public async Task Customer_balance_lock_should_allow_different_customers_in_parallel_for_inmemory_test_provider()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var customerLock = new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry());
        using var first = await customerLock.AcquireAsync(1, CancellationToken.None);

        using var second = await customerLock.AcquireAsync(2, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(1));

        Assert.NotNull(second);
    }

    [Fact]
    public async Task Customer_balance_lock_should_respect_cancellation_while_waiting_for_inmemory_test_provider()
    {
        await using var db = UnitTestContexts.CreateLoyaltyDb();
        var customerLock = new PostgresCustomerBalanceLock(db, new InProcessCustomerBalanceLockRegistry());
        using var first = await customerLock.AcquireAsync(1, CancellationToken.None);
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => customerLock.AcquireAsync(1, cts.Token));
    }
}
