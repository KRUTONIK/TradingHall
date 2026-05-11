using System.Collections.Concurrent;
using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Common.Exceptions;

namespace TradingHallERP.Infrastructure.Messaging;

public sealed class RequestCoordinator : IRequestCoordinator
{
    private readonly ConcurrentDictionary<string, TaskCompletionSource<object>> _pending = new();

    public async Task<T> WaitAsync<T>(string correlationId, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        var source = _pending.GetOrAdd(correlationId, _ => new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously));
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        using var registration = timeoutCts.Token.Register(() => source.TrySetCanceled(timeoutCts.Token));

        try
        {
            var result = await source.Task.WaitAsync(timeoutCts.Token);
            _pending.TryRemove(correlationId, out _);
            return (T)result;
        }
        catch (OperationCanceledException)
        {
            _pending.TryRemove(correlationId, out _);
            throw new TimeoutException($"Timeout waiting for correlation {correlationId}.");
        }
    }

    public void Complete<T>(string correlationId, T payload)
    {
        var source = _pending.GetOrAdd(correlationId, _ => new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously));
        source.TrySetResult(payload!);
    }

    public void Fail(string correlationId, string errorCode, string errorMessage)
    {
        var source = _pending.GetOrAdd(correlationId, _ => new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously));
        source.TrySetException(new IntegrationException(errorCode, errorMessage, 502));
    }
}
