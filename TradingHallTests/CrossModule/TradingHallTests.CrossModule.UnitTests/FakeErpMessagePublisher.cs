using System.Collections.Concurrent;
using System.Security.Claims;
using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Models;
using TradingHallERP.Infrastructure.Persistence;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using LoyaltyTradingHallERP = LoyaltyServer.Application.Abstractions.ITradingHallErpClient;
using LoyaltyMessagePublisher = LoyaltyServer.Application.Abstractions.IMessagePublisher;
using LoyaltyLoyaltySmsService = LoyaltyServer.Application.Abstractions.ILoyaltySmsService;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class FakeErpMessagePublisher : IMessagePublisher
{
    public List<(string Exchange, string MessageType, string CorrelationId, string RoutingKey, string PayloadJson)> Messages { get; } = new();

    public Task PublishAsync(string exchange, string routingKey, string messageType, string correlationId, string workstationCode, string payloadJson, CancellationToken cancellationToken = default)
    {
        Messages.Add((exchange, messageType, correlationId, routingKey, payloadJson));
        return Task.CompletedTask;
    }
}
