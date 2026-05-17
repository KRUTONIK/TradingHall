using CashDeskServer.Api.Controllers;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Admin;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Services.Invoices;
using CashDeskServer.Api.State;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Unit;

public sealed class AdminHistoryTests
{
    [Fact]
    public async Task GetShifts_WhenShiftsExist_ShouldReturnShifts()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        await storage.OpenShiftAsync("cashier-one", "Кассир 1", "WS-1", CancellationToken.None);
        await storage.OpenShiftAsync("cashier-two", "Кассир 2", "WS-2", CancellationToken.None);

        var shifts = await storage.GetShiftsAsync(new AdminShiftFilter(), CancellationToken.None);

        Assert.Equal(2, shifts.Count);
    }

    [Fact]
    public async Task GetShifts_WithCashierFilter_ShouldReturnOnlyCashierShifts()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        await storage.OpenShiftAsync("cashier-one", "Кассир 1", "WS-1", CancellationToken.None);
        await storage.OpenShiftAsync("cashier-two", "Кассир 2", "WS-2", CancellationToken.None);

        var shifts = await storage.GetShiftsAsync(
            new AdminShiftFilter { CashierLogin = "cashier-two" },
            CancellationToken.None);

        var shift = Assert.Single(shifts);
        Assert.Equal("cashier-two", shift.CashierLogin);
    }

    [Fact]
    public async Task GetShifts_WithDateFilter_ShouldReturnOnlyPeriod()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var oldShift = await storage.OpenShiftAsync("cashier-one", "Кассир 1", "WS-1", CancellationToken.None);
        var currentShift = await storage.OpenShiftAsync("cashier-two", "Кассир 2", "WS-2", CancellationToken.None);
        var oldEntity = await db.CashShifts.FirstAsync(x => x.ShiftId == oldShift.ShiftId);
        oldEntity.OpenedAt = DateTime.UtcNow.AddDays(-5);
        await db.SaveChangesAsync();

        var shifts = await storage.GetShiftsAsync(
            new AdminShiftFilter { DateFrom = DateTime.UtcNow.AddDays(-1) },
            CancellationToken.None);

        var shift = Assert.Single(shifts);
        Assert.Equal(currentShift.ShiftId, shift.ShiftId);
    }

    [Fact]
    public async Task GetShiftDetails_WhenShiftExists_ShouldReturnReceiptsAndOperations()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateFinishedReceiptAsync(storage);
        await AddLogAsync(storage, "PaymentAccepted", receipt.ShiftId, receipt.LocalReceiptId);

        var details = await storage.GetShiftDetailsAsync(receipt.ShiftId, CancellationToken.None);

        Assert.NotNull(details);
        Assert.Single(details.Receipts);
        Assert.Single(details.Payments);
        Assert.Contains(details.LastOperations, x => x.OperationType == "PaymentAccepted");
    }

    [Fact]
    public async Task GetShiftDetails_WhenShiftNotFound_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var controller = CreateAdminController(scope.CreateStorage(db), CreateManagerSession());

        var result = await controller.GetShiftDetails("missing", CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal("Смена не найдена", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task GetReceiptDetails_WhenReceiptExists_ShouldReturnItemsPaymentFiscalInvoiceAndLogs()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateFinishedReceiptAsync(storage, fiscalized: true);
        await new InvoiceService(storage).CreateInvoiceAsync(receipt.LocalReceiptId, CancellationToken.None);
        await AddLogAsync(storage, "Fiscalized", receipt.ShiftId, receipt.LocalReceiptId);

        var details = await storage.GetReceiptDetailsAsync(receipt.LocalReceiptId, CancellationToken.None);

        Assert.NotNull(details);
        Assert.NotEmpty(details.Receipt.Items);
        Assert.Equal("Cash", details.Receipt.PaymentType);
        Assert.Equal("Fiscalized", details.Receipt.FiscalStatus);
        Assert.NotNull(details.Invoice);
        Assert.Contains(details.Operations, x => x.OperationType == "Fiscalized");
    }

    [Fact]
    public async Task GetReceiptDetails_WhenReceiptNotFound_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var controller = CreateAdminController(scope.CreateStorage(db), CreateManagerSession());

        var result = await controller.GetReceiptDetails("missing", CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal("Чек не найден", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task GetOperations_WithTypeFilter_ShouldReturnOnlySelectedType()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateFinishedReceiptAsync(storage);
        await AddLogAsync(storage, "PaymentAccepted", receipt.ShiftId, receipt.LocalReceiptId);
        await AddLogAsync(storage, "ReceiptConfirmed", receipt.ShiftId, receipt.LocalReceiptId);

        var operations = await storage.GetOperationLogsAsync(
            new AdminOperationFilter { OperationType = "PaymentAccepted" },
            CancellationToken.None);

        var operation = Assert.Single(operations);
        Assert.Equal("PaymentAccepted", operation.OperationType);
    }

    [Fact]
    public async Task GetAdminReceipts_WithoutFilter_ShouldReturnReceipts()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        await CreateFinishedReceiptAsync(storage, workstationCode: "WS-1");
        await CreateFinishedReceiptAsync(storage, workstationCode: "WS-2");

        var receipts = await storage.GetAdminReceiptsAsync(new AdminReceiptFilter(), CancellationToken.None);

        Assert.Equal(2, receipts.Count);
    }

    [Fact]
    public async Task GetAdminReceipts_WithPeriod_ShouldReturnOnlyPeriod()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var oldReceipt = await CreateFinishedReceiptAsync(storage, workstationCode: "WS-1");
        var currentReceipt = await CreateFinishedReceiptAsync(storage, workstationCode: "WS-2");

        await SetReceiptDateAsync(db, oldReceipt.LocalReceiptId, new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc));
        await SetReceiptDateAsync(db, currentReceipt.LocalReceiptId, new DateTime(2026, 5, 13, 12, 0, 0, DateTimeKind.Utc));

        var receipts = await storage.GetAdminReceiptsAsync(
            new AdminReceiptFilter
            {
                DateFrom = new DateTime(2026, 5, 13, 0, 0, 0, DateTimeKind.Utc),
                DateTo = new DateTime(2026, 5, 13, 23, 59, 59, DateTimeKind.Utc)
            },
            CancellationToken.None);

        var receipt = Assert.Single(receipts);
        Assert.Equal(currentReceipt.LocalReceiptId, receipt.LocalReceiptId);
    }

    [Fact]
    public async Task GetAdminReceipts_WhenDateFromGreaterThanDateTo_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var controller = CreateAdminController(scope.CreateStorage(db), CreateManagerSession());

        var result = await controller.GetReceipts(
            new AdminReceiptFilter
            {
                DateFrom = new DateTime(2026, 5, 14),
                DateTo = new DateTime(2026, 5, 13)
            },
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Дата начала не может быть больше даты окончания", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task GetAdminReceipts_WhenDateToIsDateOnly_ShouldIncludeWholeDay()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateFinishedReceiptAsync(storage);
        await SetReceiptDateAsync(db, receipt.LocalReceiptId, new DateTime(2026, 5, 13, 23, 30, 0, DateTimeKind.Utc));
        var controller = CreateAdminController(storage, CreateManagerSession());

        var result = await controller.GetReceipts(
            new AdminReceiptFilter
            {
                DateFrom = new DateTime(2026, 5, 13),
                DateTo = new DateTime(2026, 5, 13)
            },
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var receipts = Assert.IsAssignableFrom<IReadOnlyCollection<AdminReceiptDto>>(ok.Value);
        var actual = Assert.Single(receipts);
        Assert.Equal(receipt.LocalReceiptId, actual.LocalReceiptId);
    }

    [Fact]
    public void AdminReceiptDto_ShouldNotExposeCustomerPhone()
    {
        Assert.Null(typeof(AdminReceiptDto).GetProperty("CustomerPhone"));
    }

    [Fact]
    public async Task GetAdminSummary_ShouldReturnCorrectTotals()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateFinishedReceiptAsync(storage, fiscalized: true);
        await new InvoiceService(storage).CreateInvoiceAsync(receipt.LocalReceiptId, CancellationToken.None);
        await AddLogAsync(storage, "ReceiptConfirmed", receipt.ShiftId, receipt.LocalReceiptId);

        var summary = await storage.GetAdminSummaryAsync(null, null, CancellationToken.None);

        Assert.Equal(1, summary.TotalShifts);
        Assert.Equal(1, summary.TotalReceipts);
        Assert.Equal(100m, summary.TotalAmount);
        Assert.Equal(1, summary.FiscalizedReceipts);
        Assert.Equal(1, summary.InvoicesCreated);
        Assert.Equal(1, summary.OperationsCount);
    }

    [Fact]
    public async Task AdminAction_WhenRoleIsCashier_ShouldReturnForbidden()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var controller = CreateAdminController(scope.CreateStorage(db), CreateCashierSession());

        var result = await controller.GetShifts(new AdminShiftFilter(), CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(403, objectResult.StatusCode);
        Assert.Equal("Для этого действия нужны права администратора", AssertHelper.GetError(result));
    }

    private static async Task<LocalReceipt> CreateFinishedReceiptAsync(
        ILocalCashDeskStorage storage,
        bool fiscalized = false,
        string workstationCode = TestDataFactory.WorkstationCode)
    {
        var shift = await storage.OpenShiftAsync(
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            workstationCode,
            CancellationToken.None);
        var receipt = await storage.SaveCalculatedReceiptAsync(
            TestDataFactory.CreateCalculateRequest(),
            TestDataFactory.CreateCalculateResult(),
            shift.ShiftId,
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            workstationCode,
            CancellationToken.None);

        receipt = await storage.UpdateReceiptPaymentAsync(receipt.LocalReceiptId, "Cash", 100m, CancellationToken.None);
        receipt = await storage.MarkReceiptConfirmedAsync(receipt.LocalReceiptId, CancellationToken.None);

        if (!fiscalized)
        {
            return receipt;
        }

        return await storage.UpdateFiscalInfoAsync(
            receipt.LocalReceiptId,
            TestDataFactory.CreateFiscalizationResult(),
            CancellationToken.None);
    }

    private static async Task SetReceiptDateAsync(
        CashDeskLocalDbContext db,
        string localReceiptId,
        DateTime createdAt)
    {
        var entity = await db.LocalReceipts.FirstAsync(x => x.LocalReceiptId == localReceiptId);
        entity.CreatedAt = createdAt;
        entity.UpdatedAt = createdAt;
        await db.SaveChangesAsync();
    }

    private static Task AddLogAsync(
        ILocalCashDeskStorage storage,
        string operationType,
        string shiftId,
        string localReceiptId)
    {
        return storage.AddOperationLogAsync(
            new AdminOperationLogDto(
                0,
                Guid.NewGuid().ToString("N"),
                shiftId,
                localReceiptId,
                operationType,
                TestDataFactory.CashierLogin,
                TestDataFactory.CashierName,
                "Cashier",
                TestDataFactory.WorkstationCode,
                "Тестовая операция",
                null,
                DateTime.UtcNow),
            CancellationToken.None);
    }

    private static AdminController CreateAdminController(
        ILocalCashDeskStorage storage,
        CashDeskSessionState session)
    {
        return new AdminController(storage, session);
    }

    private static CashDeskSessionState CreateManagerSession()
    {
        var session = new CashDeskSessionState();
        session.SetCashier("manager-token", TestDataFactory.ManagerLogin, TestDataFactory.ManagerName, "Manager");
        return session;
    }

    private static CashDeskSessionState CreateCashierSession()
    {
        var session = new CashDeskSessionState();
        session.SetCashier("cashier-token", TestDataFactory.CashierLogin, TestDataFactory.CashierName, "Cashier");
        return session;
    }
}
