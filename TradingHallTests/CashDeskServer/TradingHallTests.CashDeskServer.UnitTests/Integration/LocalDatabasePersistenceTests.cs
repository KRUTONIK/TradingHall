using CashDeskServer.Api.Infrastructure.Persistence;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Integration;

public sealed class LocalDatabasePersistenceTests
{
    [Fact]
    public async Task LocalDatabase_WhenDbContextRecreated_ShouldKeepShiftAndPaidReceipt()
    {
        using var scope = new LocalDbTestScope();
        string localReceiptId;

        await using (var db = scope.CreateDbContext())
        {
            var storage = scope.CreateStorage(db);
            var shift = await storage.OpenShiftAsync(
                TestDataFactory.CashierLogin,
                TestDataFactory.CashierName,
                TestDataFactory.WorkstationCode,
                CancellationToken.None);
            var receipt = await storage.SaveCalculatedReceiptAsync(
                TestDataFactory.CreateCalculateRequest(),
                TestDataFactory.CreateCalculateResult(),
                shift.ShiftId,
                TestDataFactory.CashierLogin,
                TestDataFactory.CashierName,
                TestDataFactory.WorkstationCode,
                CancellationToken.None);

            await storage.UpdateReceiptPaymentAsync(receipt.LocalReceiptId, "Cash", 100m, CancellationToken.None);
            localReceiptId = receipt.LocalReceiptId;
        }

        await using (var db = scope.CreateDbContext())
        {
            var storage = scope.CreateStorage(db);
            var currentShift = await storage.GetCurrentShiftAsync(TestDataFactory.WorkstationCode, CancellationToken.None);
            var receipt = await storage.GetReceiptAsync(localReceiptId, null, CancellationToken.None);

            Assert.NotNull(currentShift);
            Assert.NotNull(receipt);
            Assert.Equal("Paid", receipt!.Status);
            Assert.Equal("Cash", receipt.PaymentType);
            Assert.Equal(100m, receipt.PaidAmount);
        }

        Assert.True(File.Exists(scope.DbPath), "SQLite файл должен реально появиться во временной папке");
    }
}
