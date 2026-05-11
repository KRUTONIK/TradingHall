using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Services.Invoices;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Unit;

public sealed class InvoiceTests
{
    [Fact]
    public async Task CreateInvoice_WhenReceiptConfirmed_ShouldCreateInvoice()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReceiptWithStatusAsync(storage, "Confirmed");
        var service = new InvoiceService(storage);

        var response = await service.CreateInvoiceAsync(receipt.LocalReceiptId, CancellationToken.None);

        Assert.StartsWith("INV-", response.Invoice.InvoiceNumber);
        Assert.Equal("Накладная создана", response.Message);
        Assert.Equal(receipt.LocalReceiptId, response.Invoice.LocalReceiptId);
        Assert.Equal(receipt.FinalAmount, response.Invoice.TotalAmount);
        Assert.Contains("ТОВАРНАЯ НАКЛАДНАЯ", response.Invoice.InvoiceText);
        Assert.Contains(receipt.LocalReceiptId, response.Invoice.InvoiceText);
    }

    [Fact]
    public async Task CreateInvoice_WhenReceiptFiscalized_ShouldCreateInvoice()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReceiptWithStatusAsync(storage, "Fiscalized");
        var service = new InvoiceService(storage);

        var response = await service.CreateInvoiceAsync(receipt.LocalReceiptId, CancellationToken.None);

        Assert.StartsWith("INV-", response.Invoice.InvoiceNumber);
        Assert.Equal("Накладная создана", response.Message);
    }

    [Fact]
    public async Task CreateInvoice_WhenReceiptNotFound_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var service = new InvoiceService(scope.CreateStorage(db));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateInvoiceAsync("missing", CancellationToken.None));

        Assert.Equal("Чек не найден", exception.Message);
    }

    [Theory]
    [InlineData("Draft")]
    [InlineData("ReadyForPayment")]
    [InlineData("Paid")]
    [InlineData("RolledBack")]
    public async Task CreateInvoice_WhenReceiptIsNotFinished_ShouldReturnError(string status)
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReceiptWithStatusAsync(storage, status);
        var service = new InvoiceService(storage);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateInvoiceAsync(receipt.LocalReceiptId, CancellationToken.None));

        Assert.Equal("Накладную можно создать только по завершённому чеку", exception.Message);
    }

    [Fact]
    public async Task CreateInvoice_WhenInvoiceAlreadyExists_ShouldReturnExistingInvoice()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReceiptWithStatusAsync(storage, "Confirmed");
        var service = new InvoiceService(storage);

        var first = await service.CreateInvoiceAsync(receipt.LocalReceiptId, CancellationToken.None);
        var second = await service.CreateInvoiceAsync(receipt.LocalReceiptId, CancellationToken.None);

        Assert.Equal(first.Invoice.InvoiceNumber, second.Invoice.InvoiceNumber);
        Assert.Equal("Накладная по этому чеку уже создана", second.Message);
    }

    [Fact]
    public async Task PrintInvoice_WhenInvoiceExists_ShouldReturnInvoiceText()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReceiptWithStatusAsync(storage, "Confirmed");
        var service = new InvoiceService(storage);
        var invoice = await service.CreateInvoiceAsync(receipt.LocalReceiptId, CancellationToken.None);

        var print = await service.PrintInvoiceAsync(invoice.Invoice.InvoiceNumber, CancellationToken.None);

        Assert.Equal(invoice.Invoice.InvoiceNumber, print.InvoiceNumber);
        Assert.Contains("ТОВАРНАЯ НАКЛАДНАЯ", print.InvoiceText);
        Assert.Contains(receipt.LocalReceiptId, print.InvoiceText);
        Assert.Contains("Подпись покупателя", print.InvoiceText);
    }

    [Fact]
    public async Task PrintInvoice_WhenInvoiceExists_ShouldSetPrintedStatus()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReceiptWithStatusAsync(storage, "Confirmed");
        var service = new InvoiceService(storage);
        var invoice = await service.CreateInvoiceAsync(receipt.LocalReceiptId, CancellationToken.None);

        await service.PrintInvoiceAsync(invoice.Invoice.InvoiceNumber, CancellationToken.None);
        var savedInvoice = await storage.GetInvoiceByNumberAsync(invoice.Invoice.InvoiceNumber, CancellationToken.None);

        Assert.NotNull(savedInvoice);
        Assert.Equal("Printed", savedInvoice.Status);
        Assert.NotNull(savedInvoice.PrintedAt);
    }

    [Fact]
    public async Task PrintInvoice_WhenInvoiceNotFound_ShouldReturnError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var service = new InvoiceService(scope.CreateStorage(db));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.PrintInvoiceAsync("missing", CancellationToken.None));

        Assert.Equal("Накладная не найдена", exception.Message);
    }

    [Fact]
    public async Task GetInvoicesByCurrentShift_ShouldReturnShiftInvoices()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReceiptWithStatusAsync(storage, "Confirmed");
        var service = new InvoiceService(storage);
        await service.CreateInvoiceAsync(receipt.LocalReceiptId, CancellationToken.None);

        var invoices = await service.GetInvoicesByShiftAsync(receipt.ShiftId, CancellationToken.None);

        var invoice = Assert.Single(invoices);
        Assert.Equal(receipt.LocalReceiptId, invoice.LocalReceiptId);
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

        if (status == "Draft")
        {
            return await storage.CreateDraftReceiptAsync(
                TestDataFactory.CreateDraftReceiptRequest(),
                shift.ShiftId,
                TestDataFactory.CashierLogin,
                TestDataFactory.CashierName,
                TestDataFactory.WorkstationCode,
                CancellationToken.None);
        }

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

        if (status == "RolledBack")
        {
            return await storage.MarkReceiptRolledBackAsync(receipt.LocalReceiptId, CancellationToken.None);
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
}
