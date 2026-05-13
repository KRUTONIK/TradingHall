using System.Text.Json;
using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using TradingHallERP.Domain.Entities;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Concurrency;
using Microsoft.EntityFrameworkCore;
using Xunit;
using LoyaltyOffer = LoyaltyServer.Domain.Entities.Offer;
using ErpSaleItemDto = TradingHallERP.Application.Models.SaleItemDto;

namespace TradingHallTests.CrossModule.IntegrationTests;

internal sealed class TestTokenService : LoyaltyServer.Application.Abstractions.ITokenService
{
    public LoyaltyServer.Application.Models.TokenResponse CreateToken(Dictionary<string, string> claims, string role)
        => new("test-token", DateTime.UtcNow.AddHours(1), role);
}
