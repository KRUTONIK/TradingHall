using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class WorkstationServiceTests
{
    [Fact]
    public async Task Ensure_should_be_pending_when_only_cashdesk_attached()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        var service = new WorkstationService(db, new FakeQueueProvisioner());

        var response = await service.EnsureAsync(new EnsureWorkstationRequest("WS-01", "PC-01", "cashdesk"), CancellationToken.None);

        Assert.False(response.IsReady);
        Assert.Equal("WS-01", response.WorkstationCode);
        Assert.Equal("Pending", db.Workstations.Single().State);
    }

    [Fact]
    public async Task Ensure_should_mark_workstation_ready_after_cashdesk_and_loyalty_attach()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        var service = new WorkstationService(db, new FakeQueueProvisioner());

        await service.EnsureAsync(new EnsureWorkstationRequest("WS-01", "PC-01", "cashdesk"), CancellationToken.None);
        var response = await service.EnsureAsync(new EnsureWorkstationRequest("WS-01", "PC-01", "loyalty-module"), CancellationToken.None);

        Assert.True(response.IsReady);
        Assert.Equal("WS-01", response.WorkstationCode);
    }

    [Fact]
    public async Task Ensure_should_update_existing_machine_name()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        var service = new WorkstationService(db, new FakeQueueProvisioner());

        await service.EnsureAsync(new EnsureWorkstationRequest("WS-01", "PC-OLD", "cashdesk"), CancellationToken.None);
        await service.EnsureAsync(new EnsureWorkstationRequest("WS-01", "PC-NEW", "loyalty-module"), CancellationToken.None);

        Assert.Equal("PC-NEW", db.Workstations.Single().MachineName);
    }
}
