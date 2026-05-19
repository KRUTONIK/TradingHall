using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Common.Exceptions;
using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using TradingHallERP.Domain.Entities;
using TradingHallERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace TradingHallTests.TradingHallERPTests.UnitTests;

public sealed class OfflineImportTests
{
    [Fact]
    public async Task ImportOfflineCashDeskReceipt_ShouldSaveCompletedNoLoyaltyReceiptWithoutCustomerPhone()
    {
        await using var db = CreateDb();
        await SeedWorkstationAndProductAsync(db);
        var publisher = new FakeMessagePublisher();
        var service = CreateService(db, publisher);

        var result = await service.ImportOfflineCashDeskReceiptAsync(
            CreateRequest(payments:
            [
                new ConfirmReceiptPaymentDto("GiftCertificate", 25m, DateTime.UtcNow, "CERT-25"),
                new ConfirmReceiptPaymentDto("Card", 75m, DateTime.UtcNow, null, "Stripe", "cs_test_1"),
                new ConfirmReceiptPaymentDto("Cash", 20m, DateTime.UtcNow)
            ]),
            CancellationToken.None);

        Assert.Equal("ImportedOffline", result.Status);
        Assert.Empty(publisher.PublishedMessages);

        var receipt = await db.Receipts
            .Include(x => x.Items)
            .Include(x => x.Payments)
            .SingleAsync(x => x.Id == result.ReceiptId);
        Assert.True(receipt.IsOfflineReceipt);
        Assert.False(receipt.LoyaltyApplied);
        Assert.Null(receipt.CustomerPhoneSnapshot);
        Assert.Equal(120m, receipt.InitialAmount);
        Assert.Equal(120m, receipt.FinalAmount);
        Assert.Single(receipt.Items);
        Assert.Equal(3, receipt.Payments.Count);
        Assert.Contains(receipt.Payments, x => x.PaymentType == "GiftCertificate" && x.CertificateCode == "CERT-25");
        Assert.Contains(receipt.Payments, x => x.PaymentType == "Card" && x.ExternalProvider == "Stripe" && x.ExternalPaymentId == "cs_test_1");
        Assert.Contains(receipt.Payments, x => x.PaymentType == "Cash");
    }

    [Fact]
    public async Task ImportOfflineCashDeskReceipt_ShouldResolveUnknownProductIdByBarcode()
    {
        await using var db = CreateDb();
        await SeedWorkstationAndProductAsync(db);
        var service = CreateService(db);
        var request = CreateRequest(items:
        [
            new SaleItemDto(999, 1m, 120m, Barcode: "100000000001", ProductName: "Milk")
        ]);

        var result = await service.ImportOfflineCashDeskReceiptAsync(request, CancellationToken.None);

        var receiptItem = await db.ReceiptItems.SingleAsync(x => x.ReceiptId == result.ReceiptId);
        Assert.Equal(1, receiptItem.ProductId);
    }

    [Fact]
    public async Task ImportOfflineCashDeskReceipt_ShouldReturnExistingReceipt_WhenImportedAgain()
    {
        await using var db = CreateDb();
        await SeedWorkstationAndProductAsync(db);
        var service = CreateService(db);
        var request = CreateRequest(localReceiptId: "local-repeat", correlationId: "corr-repeat");

        var first = await service.ImportOfflineCashDeskReceiptAsync(request, CancellationToken.None);
        var second = await service.ImportOfflineCashDeskReceiptAsync(request, CancellationToken.None);

        Assert.Equal(first.ReceiptId, second.ReceiptId);
        Assert.Equal(1, await db.Receipts.CountAsync());
    }

    [Fact]
    public async Task ImportOfflineCashDeskReceipt_ShouldReturnValidationError_WhenProductNotFound()
    {
        await using var db = CreateDb();
        db.Workstations.Add(new Workstation
        {
            WorkstationCode = "WS-01",
            MachineName = "cashdesk-pc",
            CashdeskAttached = true,
            LoyaltyAttached = false,
            LastSeenAt = DateTime.UtcNow,
            State = "Ready"
        });
        await db.SaveChangesAsync();
        var service = CreateService(db);

        var ex = await Assert.ThrowsAsync<ValidationExceptionEx>(() =>
            service.ImportOfflineCashDeskReceiptAsync(
                CreateRequest(items:
                [
                    new SaleItemDto(999, 1m, 120m, Barcode: "missing", ProductName: "Unknown")
                ]),
                CancellationToken.None));

        Assert.Contains("Товар не найден в ERP при импорте offline-чека", ex.Message);
    }

    private static ImportOfflineCashDeskReceiptRequest CreateRequest(
        string localReceiptId = "local-1",
        string correlationId = "corr-1",
        IReadOnlyCollection<SaleItemDto>? items = null,
        IReadOnlyCollection<ConfirmReceiptPaymentDto>? payments = null)
    {
        return new ImportOfflineCashDeskReceiptRequest(
            "POS",
            120m,
            120m,
            "WS-01",
            items ?? [new SaleItemDto(1, 1m, 120m, Barcode: "100000000001", ProductName: "Milk")],
            localReceiptId,
            "cashier",
            "Cashier",
            "shift-1",
            CustomerPhone: null,
            PaymentType: "Mixed",
            PaidAmount: 120m,
            PaidAt: DateTime.UtcNow,
            Payments: payments ?? [new ConfirmReceiptPaymentDto("Card", 120m, DateTime.UtcNow, null, "Stripe", "cs_test_1")],
            IsOfflineReceipt: true,
            LoyaltyApplied: false,
            CreatedAt: DateTime.UtcNow,
            CorrelationId: correlationId);
    }

    private static async Task SeedWorkstationAndProductAsync(ErpDbContext db)
    {
        db.Workstations.Add(new Workstation
        {
            WorkstationCode = "WS-01",
            MachineName = "cashdesk-pc",
            CashdeskAttached = true,
            LoyaltyAttached = false,
            LastSeenAt = DateTime.UtcNow,
            State = "Ready"
        });
        db.Products.Add(new Product
        {
            Id = 1,
            Name = "Milk",
            Barcode = "100000000001",
            CategoryId = 1,
            Price = 120m,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    private static SalesWorkflowService CreateService(
        ErpDbContext db,
        FakeMessagePublisher? publisher = null)
    {
        return new SalesWorkflowService(
            db,
            publisher ?? new FakeMessagePublisher(),
            new FakeRequestCoordinator());
    }

    private static ErpDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ErpDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ErpDbContext(options);
    }

    private sealed class FakeMessagePublisher : IMessagePublisher
    {
        public List<string> PublishedMessages { get; } = new();

        public Task PublishAsync(
            string exchange,
            string routingKey,
            string messageType,
            string correlationId,
            string workstationCode,
            string payloadJson,
            CancellationToken cancellationToken = default)
        {
            PublishedMessages.Add(messageType);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeRequestCoordinator : IRequestCoordinator
    {
        public Task<T> WaitAsync<T>(
            string correlationId,
            TimeSpan timeout,
            CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public void Complete<T>(string correlationId, T payload)
        {
        }

        public void Fail(string correlationId, string errorCode, string errorMessage)
        {
        }
    }
}
