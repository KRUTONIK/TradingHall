using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Domain.Entities;

namespace LoyaltyServer.Infrastructure.Messaging;

public sealed class OutboxMessagePublisher : IMessagePublisher
{
    private readonly ILoyaltyDbContext _dbContext;

    public OutboxMessagePublisher(ILoyaltyDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task PublishAsync(
        string exchange,
        string routingKey,
        string messageType,
        string correlationId,
        string workstationCode,
        string payloadJson,
        CancellationToken cancellationToken = default)
    {
        _dbContext.OutboxMessages.Add(new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Exchange = exchange,
            RoutingKey = routingKey,
            MessageType = messageType,
            CorrelationId = correlationId,
            WorkstationCode = workstationCode,
            PayloadJson = payloadJson,
            Status = "Pending",
            CreatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
