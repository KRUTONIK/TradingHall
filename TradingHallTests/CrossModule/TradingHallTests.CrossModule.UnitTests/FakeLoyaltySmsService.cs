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

public sealed class FakeLoyaltySmsService : LoyaltyLoyaltySmsService
{
    public List<(string Phone, string Type, string Text)> SentTexts { get; } = new();
    public List<(string Phone, string Purpose, string Code)> SentCodes { get; } = new();

    public Task SendCodeAsync(string phone, string purpose, string code, CancellationToken cancellationToken)
    {
        SentCodes.Add((phone, purpose, code));
        return Task.CompletedTask;
    }

    public Task SendTextAsync(string phone, string type, string text, CancellationToken cancellationToken)
    {
        SentTexts.Add((phone, type, text));
        return Task.CompletedTask;
    }

    public Task<bool> PingAsync(CancellationToken cancellationToken) => Task.FromResult(true);
}
