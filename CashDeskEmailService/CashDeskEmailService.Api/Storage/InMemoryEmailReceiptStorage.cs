using System.Collections.Concurrent;
using CashDeskEmailService.Api.Models;

namespace CashDeskEmailService.Api.Storage;

public sealed class InMemoryEmailReceiptStorage : IEmailReceiptStorage
{
    private readonly ConcurrentDictionary<string, EmailReceiptMessage> _messages = new();

    public Task SaveAsync(EmailReceiptMessage message, CancellationToken cancellationToken)
    {
        _messages[message.MessageId] = message;
        return Task.CompletedTask;
    }

    public Task<EmailReceiptMessage?> GetAsync(string messageId, CancellationToken cancellationToken)
    {
        _messages.TryGetValue(messageId, out var message);
        return Task.FromResult(message);
    }

    public Task<IReadOnlyCollection<EmailReceiptMessage>> GetAllAsync(CancellationToken cancellationToken)
    {
        var messages = _messages.Values
            .OrderByDescending(x => x.CreatedAt)
            .Take(100)
            .ToList();

        return Task.FromResult<IReadOnlyCollection<EmailReceiptMessage>>(messages);
    }
}
