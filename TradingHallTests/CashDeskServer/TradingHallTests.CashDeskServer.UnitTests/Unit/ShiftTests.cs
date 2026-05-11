using CashDeskServer.Api.Controllers;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Unit;

public sealed class ShiftTests
{
    [Fact]
    public async Task OpenShift_WhenCashierLoggedIn_ShouldCreateOpenShift()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var controller = CreateShiftController(scope.CreateStorage(db), CreateLoggedSession());

        var result = await controller.Open(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var shift = Assert.IsType<CashDeskServer.Api.Models.Shifts.CashShift>(ok.Value);
        Assert.Equal("Open", shift.Status);
    }

    [Fact]
    public async Task OpenShift_WhenCashierNotLoggedIn_ShouldReturnUnauthorized()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var controller = CreateShiftController(scope.CreateStorage(db), new CashDeskSessionState());

        var result = await controller.Open(CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);
        Assert.Equal("Сначала войдите под кассиром", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task OpenShift_WhenShiftAlreadyOpen_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var controller = CreateShiftController(storage, CreateLoggedSession());

        await controller.Open(CancellationToken.None);
        var result = await controller.Open(CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Смена уже открыта", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task Current_WhenShiftOpen_ShouldReturnCurrentShift()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var session = CreateLoggedSession();
        await storage.OpenShiftAsync(
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);
        var controller = CreateShiftController(storage, session);

        var result = await controller.Current(CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public async Task CloseShift_WhenShiftIsNotOpen_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var controller = CreateShiftController(scope.CreateStorage(db), CreateLoggedSession());

        var result = await controller.Close(CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Сейчас нет открытой смены", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task CloseShift_WhenReceiptIsNotFinished_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var shift = await OpenShiftAsync(storage);
        await storage.SaveCalculatedReceiptAsync(
            TestDataFactory.CreateCalculateRequest(),
            TestDataFactory.CreateCalculateResult(),
            shift.ShiftId,
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);
        var controller = CreateShiftController(storage, CreateLoggedSession());

        var result = await controller.Close(CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Нельзя закрыть смену, пока есть незавершённые или несинхронизированные чеки", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task CloseShift_WhenAllReceiptsFinished_ShouldCloseShift()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        await CreateConfirmedReceiptAsync(storage);
        var controller = CreateShiftController(storage, CreateLoggedSession());

        var result = await controller.Close(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Contains("100", ok.Value!.ToString());
    }

    [Fact]
    public async Task CloseShift_WhenClosed_ShouldFillClosedAt()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        await CreateConfirmedReceiptAsync(storage);

        var result = await storage.CloseShiftAsync(TestDataFactory.WorkstationCode, CancellationToken.None);

        Assert.NotNull(result.ClosedAt);
        Assert.Equal(1, result.TotalReceipts);
        Assert.Equal(100m, result.TotalAmount);
    }

    [Fact]
    public async Task ConfirmReceipt_WhenReceiptPaid_ShouldUpdateShiftTotals()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);

        await CreateConfirmedReceiptAsync(storage);
        var shift = await storage.GetCurrentShiftAsync(TestDataFactory.WorkstationCode, CancellationToken.None);

        Assert.NotNull(shift);
        Assert.Equal(1, shift!.TotalReceipts);
        Assert.Equal(100m, shift.TotalAmount);
    }

    [Fact]
    public async Task ConfirmReceipt_WhenCalledTwice_ShouldNotIncreaseShiftTotalsTwice()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateConfirmedReceiptAsync(storage);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            storage.MarkReceiptConfirmedAsync(receipt.LocalReceiptId, CancellationToken.None));
        var shift = await storage.GetCurrentShiftAsync(TestDataFactory.WorkstationCode, CancellationToken.None);

        Assert.Equal("Покупка уже подтверждена", exception.Message);
        Assert.NotNull(shift);
        Assert.Equal(1, shift!.TotalReceipts);
        Assert.Equal(100m, shift.TotalAmount);
    }

    private static async Task<CashDeskServer.Api.Models.Shifts.CashShift> OpenShiftAsync(ILocalCashDeskStorage storage)
    {
        return await storage.OpenShiftAsync(
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);
    }

    private static async Task<LocalReceipt> CreateConfirmedReceiptAsync(ILocalCashDeskStorage storage)
    {
        var shift = await OpenShiftAsync(storage);
        var receipt = await storage.SaveCalculatedReceiptAsync(
            TestDataFactory.CreateCalculateRequest(),
            TestDataFactory.CreateCalculateResult(),
            shift.ShiftId,
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);

        await storage.UpdateReceiptPaymentAsync(receipt.LocalReceiptId, "Cash", 100m, CancellationToken.None);
        return await storage.MarkReceiptConfirmedAsync(receipt.LocalReceiptId, CancellationToken.None);
    }

    private static ShiftController CreateShiftController(ILocalCashDeskStorage storage, CashDeskSessionState session)
    {
        return new ShiftController(session, storage, CreateProvider());
    }

    private static CashDeskSessionState CreateLoggedSession()
    {
        var session = new CashDeskSessionState();
        session.SetCashier("token-test", TestDataFactory.CashierLogin, TestDataFactory.CashierName);
        session.SetWorkstation(TestDataFactory.WorkstationCode);
        return session;
    }

    private static WorkstationCodeProvider CreateProvider()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["WORKSTATION_CODE"] = TestDataFactory.WorkstationCode
            })
            .Build();

        return new WorkstationCodeProvider(config);
    }
}
