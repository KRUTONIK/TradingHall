using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class CustomerAndWorkflowEdgeTests
{
    [Fact]
    public async Task CustomerCardService_should_return_active_coupons_for_customer()
    {
        var session = new SessionContext();
        session.Set(new SessionToken("desktop-token", DateTime.UtcNow.AddHours(1), "Manager", "manager"));
        var offers = new FakeOffersApiClient();
        var service = new CustomerCardService(new FakeCustomersApiClient(), offers, session, new InputValidator());

        var result = await service.GetCouponsAsync("+79990001122", CancellationToken.None);

        Assert.NotEmpty(result);
        Assert.Contains(result, x => x.Name.Contains("Общая"));
    }

    [Fact]
    public async Task CustomerCardService_should_require_active_session_for_search()
    {
        var service = new CustomerCardService(new FakeCustomersApiClient(), new FakeOffersApiClient(), new SessionContext(), new InputValidator());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SearchAsync("+79990001122", CancellationToken.None));
    }

    [Fact]
    public async Task PurchaseWorkflowService_should_use_overridden_workstation_code_for_ensure_and_confirm()
    {
        var sales = new CapturingSalesApi();
        var session = new SessionContext();
        session.Set(new SessionToken("desktop-token", DateTime.UtcNow.AddHours(1), "Manager", "manager"));
        var service = new PurchaseWorkflowService(sales, new FakeReceiptPrinterAdapter(), new DesktopClientOptions { WorkstationCode = "WS-DEFAULT" }, session, new InputValidator());

        await service.EnsureWorkstationAsync("WS-ALT", CancellationToken.None);
        await service.ConfirmAsync(44, "WS-ALT", CancellationToken.None);

        Assert.Equal("WS-ALT", sales.LastEnsuredWorkstation);
        Assert.Equal("WS-ALT", sales.LastConfirmedWorkstation);
    }

    [Fact]
    public async Task PurchaseWorkflowService_should_forward_cancel_reason()
    {
        var sales = new CapturingSalesApi();
        var session = new SessionContext();
        session.Set(new SessionToken("desktop-token", DateTime.UtcNow.AddHours(1), "Manager", "manager"));
        var service = new PurchaseWorkflowService(sales, new FakeReceiptPrinterAdapter(), new DesktopClientOptions { WorkstationCode = "WS-01" }, session, new InputValidator());

        await service.CancelPurchaseAsync(77, "Отмена на кассе", CancellationToken.None);

        Assert.Equal("Отмена на кассе", sales.LastRollbackReason);
        Assert.Equal("WS-01", sales.LastRollbackWorkstation);
    }

    private sealed class CapturingSalesApi : ISalesApiClient
    {
        public string? LastEnsuredWorkstation { get; private set; }
        public string? LastConfirmedWorkstation { get; private set; }
        public string? LastRollbackReason { get; private set; }
        public string? LastRollbackWorkstation { get; private set; }

        public Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, string machineName, string token, CancellationToken cancellationToken)
        {
            LastEnsuredWorkstation = workstationCode;
            return Task.FromResult(new EnsureWorkstationModel(workstationCode, $"queue.{workstationCode}", true));
        }

        public Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, string token, CancellationToken cancellationToken)
            => Task.FromResult(new PurchaseLoyaltyResultModel(1, "Calculated", request.InitialAmount, 0m, 0m, 0m, null, null, Array.Empty<int>()));

        public Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, string token, CancellationToken cancellationToken)
        {
            LastConfirmedWorkstation = workstationCode;
            return Task.FromResult(new WorkflowOperationModel(receiptId, "Confirmed", "ok"));
        }

        public Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, string token, CancellationToken cancellationToken)
        {
            LastRollbackReason = reason;
            LastRollbackWorkstation = workstationCode;
            return Task.FromResult(new WorkflowOperationModel(receiptId, "RolledBack", reason));
        }

        public Task<ReceiptStatusModel> GetReceiptAsync(int receiptId, string token, CancellationToken cancellationToken)
            => Task.FromResult(new ReceiptStatusModel(receiptId, "New", "POS", 0m, 0m, 0m, null, null, null));
    }
}
