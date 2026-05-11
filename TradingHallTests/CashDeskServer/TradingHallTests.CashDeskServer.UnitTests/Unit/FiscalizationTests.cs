using CashDeskServer.Api.Controllers;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Fiscal;
using CashDeskServer.Api.Services.Fiscal;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Unit;

public sealed class FiscalizationTests
{
    [Fact]
    public async Task Fiscalize_WhenReceiptConfirmed_ShouldSaveFiscalData()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReceiptWithStatusAsync(storage, "Confirmed");
        var controller = CreateController(storage);

        var result = await controller.Fiscalize(receipt.LocalReceiptId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<FiscalizeReceiptResponse>(ok.Value);
        Assert.Equal("Fiscalized", response.Receipt.FiscalStatus);
        Assert.Equal("Fiscalized", response.Receipt.Status);
        Assert.False(string.IsNullOrWhiteSpace(response.FiscalNumber));
        Assert.False(string.IsNullOrWhiteSpace(response.FiscalDocumentNumber));
        Assert.False(string.IsNullOrWhiteSpace(response.FiscalSign));
        Assert.NotNull(response.FiscalizedAt);
    }

    [Fact]
    public async Task Fiscalize_WhenReceiptAlreadyFiscalized_ShouldReturnExistingData()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReceiptWithStatusAsync(storage, "Fiscalized");
        var controller = CreateController(storage);

        var result = await controller.Fiscalize(receipt.LocalReceiptId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<FiscalizeReceiptResponse>(ok.Value);
        Assert.Equal("Чек уже фискализирован", response.Message);
        Assert.Equal(receipt.FiscalNumber, response.FiscalNumber);
    }

    [Fact]
    public async Task Fiscalize_WhenReceiptDoesNotExist_ShouldReturnNotFound()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var controller = CreateController(scope.CreateStorage(db));

        var result = await controller.Fiscalize("missing", CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal("Чек не найден", AssertHelper.GetError(result));
    }

    [Theory]
    [InlineData("ReadyForPayment")]
    [InlineData("Paid")]
    public async Task Fiscalize_WhenReceiptIsNotConfirmed_ShouldReturnBadRequest(string status)
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReceiptWithStatusAsync(storage, status);
        var controller = CreateController(storage);

        var result = await controller.Fiscalize(receipt.LocalReceiptId, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Фискализировать можно только подтверждённый чек", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task Fiscalize_WhenReceiptAmountIsZero_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReceiptWithStatusAsync(storage, "Confirmed");
        var entity = await db.LocalReceipts.FirstAsync(x => x.LocalReceiptId == receipt.LocalReceiptId);
        entity.FinalAmount = 0m;
        entity.PaidAmount = 0m;
        await db.SaveChangesAsync();
        var controller = CreateController(storage);

        var result = await controller.Fiscalize(receipt.LocalReceiptId, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Сумма чека должна быть больше нуля", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task Print_WhenReceiptConfirmed_ShouldReturnReceiptText()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReceiptWithStatusAsync(storage, "Confirmed");
        var controller = CreateController(storage);

        var result = await controller.Print(receipt.LocalReceiptId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<PrintReceiptResponse>(ok.Value);
        Assert.Contains("КАССОВЫЙ ЧЕК", response.ReceiptText);
        Assert.Contains(receipt.LocalReceiptId, response.ReceiptText);
        Assert.Contains(receipt.ErpReceiptId.ToString(), response.ReceiptText);
        Assert.Contains(TestDataFactory.CashierName, response.ReceiptText);
        Assert.Contains(TestDataFactory.WorkstationCode, response.ReceiptText);
        Assert.Contains("Молоко", response.ReceiptText);
        Assert.Contains("100", response.ReceiptText);
        Assert.Contains("Cash", response.ReceiptText);
        Assert.Contains("Чек ещё не фискализирован", response.ReceiptText);
        Assert.Contains("Спасибо за покупку!", response.ReceiptText);
    }

    [Fact]
    public async Task Print_WhenReceiptFiscalized_ShouldContainFiscalData()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReceiptWithStatusAsync(storage, "Fiscalized");
        var controller = CreateController(storage);

        var result = await controller.Print(receipt.LocalReceiptId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<PrintReceiptResponse>(ok.Value);
        Assert.Contains(receipt.FiscalNumber!, response.ReceiptText);
        Assert.Contains(receipt.FiscalDocumentNumber!, response.ReceiptText);
        Assert.Contains(receipt.FiscalSign!, response.ReceiptText);
    }

    [Fact]
    public async Task Print_WhenReceiptDoesNotExist_ShouldReturnNotFound()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var controller = CreateController(scope.CreateStorage(db));

        var result = await controller.Print("missing", CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal("Чек не найден", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task Print_WhenReceiptIsNotConfirmed_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReceiptWithStatusAsync(storage, "ReadyForPayment");
        var controller = CreateController(storage);

        var result = await controller.Print(receipt.LocalReceiptId, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Печатать можно только подтверждённый чек", AssertHelper.GetError(result));
    }

    private static async Task<LocalReceipt> CreateReceiptWithStatusAsync(
        ILocalCashDeskStorage storage,
        string status)
    {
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

        if (status == "ReadyForPayment")
        {
            return receipt;
        }

        receipt = await storage.UpdateReceiptPaymentAsync(receipt.LocalReceiptId, "Cash", 100m, CancellationToken.None);
        if (status == "Paid")
        {
            return receipt;
        }

        receipt = await storage.MarkReceiptConfirmedAsync(receipt.LocalReceiptId, CancellationToken.None);
        if (status == "Confirmed")
        {
            return receipt;
        }

        return await storage.UpdateFiscalInfoAsync(
            receipt.LocalReceiptId,
            TestDataFactory.CreateFiscalizationResult(),
            CancellationToken.None);
    }

    private static FiscalController CreateController(ILocalCashDeskStorage storage)
    {
        return new FiscalController(storage, new FiscalPrinterStubService());
    }
}
