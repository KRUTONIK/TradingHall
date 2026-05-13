using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using LoyaltyServer.Domain.Entities;
using LoyaltyServer.Infrastructure.Security;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

internal sealed class ChangingRoleTradingHallERP : ITradingHallErpClient
{
    public Task<LoyaltyServer.Application.Models.EnsureWorkstationResponse> AttachWorkstationAsync(string workstationCode, string machineName, CancellationToken cancellationToken)
    => Task.FromResult(new LoyaltyServer.Application.Models.EnsureWorkstationResponse(workstationCode, $"desktop.receipts.{workstationCode}", true));
    public Task<CashierMirrorDto> CashierLoginAsync(string login, string password, CancellationToken cancellationToken) => Task.FromResult(new CashierMirrorDto(7, "Manager Name", "Manager"));
    public Task<bool> PingAsync(CancellationToken cancellationToken) => Task.FromResult(true);
}
