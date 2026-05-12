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

public sealed class FakeQueueProvisioner : IQueueProvisioner
{
    public Task EnsureErpEventQueueAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task EnsureWorkstationQueueAsync(string workstationCode, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
