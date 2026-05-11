using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Common.Exceptions;
using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using TradingHallERP.Domain.Entities;
using TradingHallERP.Infrastructure.Persistence;
using TradingHallERP.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace TradingHallTests.TradingHallERPTests.UnitTests;

public sealed class ErpAuthAndWorkstationTests
{
    [Fact]
    public async Task AuthService_ShouldReturnCashierRole_WhenCredentialsAreValid()
    {
        await using var db = CreateDb();
        var hasher = new Sha256PasswordHasher();
        db.Cashiers.Add(new Cashier
        {
            Login = "cashier",
            Name = "Иван Кассир",
            Role = "Cashier",
            PasswordHash = hasher.Hash("1234"),
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new AuthService(db, hasher);
        var result = await service.LoginAsync(new CashierLoginRequest("cashier", "1234"), CancellationToken.None);

        Assert.Equal("Иван Кассир", result.CashierName);
        Assert.Equal("Cashier", result.Role);
    }

    [Fact]
    public async Task AuthService_ShouldRejectDeletedCashier()
    {
        await using var db = CreateDb();
        var hasher = new Sha256PasswordHasher();
        db.Cashiers.Add(new Cashier
        {
            Login = "blocked",
            Name = "Уволенный кассир",
            Role = "Cashier",
            PasswordHash = hasher.Hash("1234"),
            IsDeleted = true,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new AuthService(db, hasher);

        await Assert.ThrowsAsync<UnauthorizedExceptionEx>(() =>
            service.LoginAsync(new CashierLoginRequest("blocked", "1234"), CancellationToken.None));
    }

    [Fact]
    public async Task WorkstationService_ShouldBecomeReady_WhenCashDeskAndLoyaltyAreAttached()
    {
        await using var db = CreateDb();
        var provisioner = new FakeQueueProvisioner();
        var service = new WorkstationService(db, provisioner);

        var cashDesk = await service.EnsureAsync(
            new EnsureWorkstationRequest("WS-01", "cashdesk-pc", "cashdesk"), CancellationToken.None);
        var loyalty = await service.EnsureAsync(
            new EnsureWorkstationRequest("WS-01", "loyalty-pc", "loyalty-module"), CancellationToken.None);

        Assert.False(cashDesk.IsReady);
        Assert.True(loyalty.IsReady);
        Assert.Contains("WS-01", loyalty.QueueName);
        Assert.Equal(2, provisioner.EnsureCalls.Count);
    }

    [Fact]
    public void SubmitCashDeskReceiptRequest_ShouldKeepCashierAndLocalReceiptMetadata()
    {
        var request = new SubmitCashDeskReceiptRequest(
            "POS-01",
            250m,
            "WS-01",
            "corr-1",
            new[] { new SaleItemDto(1, 2m, 125m) },
            LocalReceiptId: "local-1",
            CashierLogin: "cashier",
            CashierName: "Иван Кассир",
            ShiftId: "shift-1");

        Assert.Equal("local-1", request.LocalReceiptId);
        Assert.Equal("cashier", request.CashierLogin);
        Assert.Equal("Иван Кассир", request.CashierName);
        Assert.Equal("shift-1", request.ShiftId);
    }

    private static ErpDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ErpDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ErpDbContext(options);
    }

    private sealed class FakeQueueProvisioner : IQueueProvisioner
    {
        public List<string> EnsureCalls { get; } = new();
        public Task EnsureErpEventQueueAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task EnsureWorkstationQueueAsync(string workstationCode, CancellationToken cancellationToken = default)
        {
            EnsureCalls.Add(workstationCode);
            return Task.CompletedTask;
        }
    }
}
