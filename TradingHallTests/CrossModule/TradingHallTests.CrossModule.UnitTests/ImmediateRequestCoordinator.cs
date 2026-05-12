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

public sealed class ImmediateRequestCoordinator : IRequestCoordinator
{
    private readonly object _payload;

    public ImmediateRequestCoordinator(object payload)
    {
        _payload = payload;
    }

    public Task<T> WaitAsync<T>(string correlationId, TimeSpan timeout, CancellationToken cancellationToken = default)
        => Task.FromResult((T)_payload);

    public void Complete<T>(string correlationId, T payload)
    {
    }

    public void Fail(string correlationId, string errorCode, string errorMessage)
    {
    }
}
