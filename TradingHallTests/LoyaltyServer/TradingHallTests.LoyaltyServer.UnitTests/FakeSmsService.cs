using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Concurrency;
using LoyaltyServer.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace TradingHallTests.LoyaltyServerTests.UnitTests;

internal sealed class FakeSmsService : ILoyaltySmsService
{
    public List<(string Phone, string Type, string Text)> Texts { get; } = new();
    public List<(string Phone, string Purpose, string Code)> Codes { get; } = new();
    public Task SendCodeAsync(string phone, string purpose, string code, CancellationToken cancellationToken)
    {
        Codes.Add((phone, purpose, code));
        return Task.CompletedTask;
    }
    public Task SendTextAsync(string phone, string type, string text, CancellationToken cancellationToken)
    {
        Texts.Add((phone, type, text));
        return Task.CompletedTask;
    }
    public Task<bool> PingAsync(CancellationToken cancellationToken) => Task.FromResult(true);
}
