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

internal sealed class FakeErpClient : ITradingHallErpClient
{
    public List<ProductReferenceDto> Products { get; } = new();
    public List<CategoryReferenceDto> Categories { get; } = new();
    public List<string> ForwardedTokens { get; } = new();

    public Task<CashierMirrorDto> CashierLoginAsync(string login, string password, CancellationToken cancellationToken)
        => Task.FromResult(new CashierMirrorDto(1, "Кассир", "Cashier"));
    public Task<LoyaltyServer.Application.Models.EnsureWorkstationResponse> AttachWorkstationAsync(string workstationCode, string machineName, CancellationToken cancellationToken)
    => Task.FromResult(new LoyaltyServer.Application.Models.EnsureWorkstationResponse(workstationCode, $"desktop.receipts.{workstationCode}", true));
    public Task<bool> PingAsync(CancellationToken cancellationToken) => Task.FromResult(true);
    public Task<IReadOnlyCollection<ProductReferenceDto>> GetProductsAsync(string accessToken, CancellationToken cancellationToken)
    {
        ForwardedTokens.Add(accessToken);
        return Task.FromResult<IReadOnlyCollection<ProductReferenceDto>>(Products);
    }
    public Task<IReadOnlyCollection<CategoryReferenceDto>> GetCategoriesAsync(string accessToken, CancellationToken cancellationToken)
    {
        ForwardedTokens.Add(accessToken);
        return Task.FromResult<IReadOnlyCollection<CategoryReferenceDto>>(Categories);
    }
}
