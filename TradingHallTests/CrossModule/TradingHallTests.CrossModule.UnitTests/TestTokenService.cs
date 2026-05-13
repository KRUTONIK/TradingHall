using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Security;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

internal sealed class TestTokenService : ITokenService
{
    public TokenResponse CreateToken(Dictionary<string, string> claims, string role) => new("token", DateTime.UtcNow.AddHours(1), role);
}
