using LoyaltySmsService.Api.Models;

namespace LoyaltySmsService.Api.Storage;

public sealed class InMemorySmsMessageStore
{
    private readonly List<SmsMessage> _messages = new();
    private readonly object _lock = new();

    public Task AddAsync(SmsMessage message, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            _messages.Add(message);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<SmsMessage>> GetAllAsync(CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyCollection<SmsMessage>>(_messages.ToList());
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
