namespace LoyaltySmsService.InMemoryDebug;

public sealed class InMemoryDebugSmsStore
{
    private readonly List<InMemoryDebugSmsMessage> _messages = new();
    private readonly object _lock = new();

    public Task AddAsync(InMemoryDebugSmsMessage message, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _messages.Add(message);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<InMemoryDebugSmsMessage>> GetAllAsync(CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyCollection<InMemoryDebugSmsMessage>>(_messages.ToList());
        }
    }

    public Task ClearAsync(CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _messages.Clear();
        }

        return Task.CompletedTask;
    }
}
