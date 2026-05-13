using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Common.Exceptions;
using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using TradingHallERP.Domain.Entities;
using TradingHallERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace TradingHallTests.TradingHallERPTests.UnitTests;

public sealed class GiftCertificateServiceTests
{
    [Fact]
    public async Task Validate_ShouldReturnCertificate_WhenCodeIsActive()
    {
        await using var db = CreateDb();
        db.GiftCertificates.Add(CreateCertificate("CERT-1000", 1000m));
        await db.SaveChangesAsync();
        var service = new GiftCertificateService(db);

        var result = await service.ValidateAsync(
            new ValidateGiftCertificateRequest("cert-1000", 250m),
            CancellationToken.None);

        Assert.True(result.IsValid);
        Assert.Equal("CERT-1000", result.Code);
        Assert.Equal(1000m, result.Balance);
    }

    [Fact]
    public async Task Validate_ShouldRejectMissingCertificate()
    {
        await using var db = CreateDb();
        var service = new GiftCertificateService(db);

        await Assert.ThrowsAsync<ValidationExceptionEx>(() =>
            service.ValidateAsync(new ValidateGiftCertificateRequest("UNKNOWN", 100m), CancellationToken.None));
    }

    [Theory]
    [InlineData("Blocked")]
    [InlineData("Used")]
    public async Task Validate_ShouldRejectInactiveCertificate(string status)
    {
        await using var db = CreateDb();
        db.GiftCertificates.Add(CreateCertificate("CERT-500", 500m, status));
        await db.SaveChangesAsync();
        var service = new GiftCertificateService(db);

        await Assert.ThrowsAsync<ValidationExceptionEx>(() =>
            service.ValidateAsync(new ValidateGiftCertificateRequest("CERT-500", 100m), CancellationToken.None));
    }

    [Fact]
    public async Task Validate_ShouldRejectAmountGreaterThanBalance()
    {
        await using var db = CreateDb();
        db.GiftCertificates.Add(CreateCertificate("CERT-500", 500m));
        await db.SaveChangesAsync();
        var service = new GiftCertificateService(db);

        await Assert.ThrowsAsync<ValidationExceptionEx>(() =>
            service.ValidateAsync(new ValidateGiftCertificateRequest("CERT-500", 600m), CancellationToken.None));
    }

    [Fact]
    public async Task Redeem_ShouldDecreaseBalanceAndMarkUsedWhenFullySpent()
    {
        await using var db = CreateDb();
        db.GiftCertificates.Add(CreateCertificate("CERT-500", 500m));
        await db.SaveChangesAsync();
        var service = new GiftCertificateService(db);

        var result = await service.RedeemAsync(
            new RedeemGiftCertificateRequest("CERT-500", 500m, "local-1"),
            CancellationToken.None);

        Assert.Equal(0m, result.Balance);
        Assert.Equal("Used", result.Status);
        Assert.Equal("local-1", result.LastReceiptId);
        Assert.NotNull(result.UsedAt);
    }

    [Fact]
    public async Task Confirm_ShouldRedeemGiftCertificatePayments()
    {
        await using var db = CreateDb();
        db.GiftCertificates.Add(CreateCertificate("CERT-1000", 1000m));
        var receipt = new Receipt
        {
            Status = "ReadyForPayment",
            DeviceCode = "POS",
            InitialAmount = 500m,
            FinalAmount = 500m,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Receipts.Add(receipt);
        await db.SaveChangesAsync();

        var service = new SalesWorkflowService(
            db,
            new FakeMessagePublisher(),
            new ImmediateRequestCoordinator(new WorkflowResult(receipt.Id, "Confirmed", "ok")));

        var result = await service.ConfirmAsync(
            new ConfirmReceiptRequest(
                receipt.Id,
                "WS-01",
                LocalReceiptId: "local-1",
                PaymentType: "GiftCertificate",
                PaidAmount: 200m,
                FinalAmount: 500m,
                Payments: new[]
                {
                    new ConfirmReceiptPaymentDto("GiftCertificate", 200m, DateTime.UtcNow, "CERT-1000")
                }),
            CancellationToken.None);

        var certificate = await db.GiftCertificates.SingleAsync(x => x.Code == "CERT-1000");
        Assert.Equal("Confirmed", result.Status);
        Assert.Equal(800m, certificate.Balance);
        Assert.Equal("Active", certificate.Status);
        Assert.Equal("local-1", certificate.LastReceiptId);
    }

    private static ErpDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ErpDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ErpDbContext(options);
    }

    private static GiftCertificate CreateCertificate(
        string code,
        decimal balance,
        string status = "Active")
    {
        return new GiftCertificate
        {
            Code = code,
            InitialAmount = balance,
            Balance = balance,
            Status = status,
            CreatedAt = DateTime.UtcNow
        };
    }

    private sealed class FakeMessagePublisher : IMessagePublisher
    {
        public Task PublishAsync(
            string exchange,
            string routingKey,
            string messageType,
            string correlationId,
            string workstationCode,
            string payload,
            CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class ImmediateRequestCoordinator : IRequestCoordinator
    {
        private readonly object _result;

        public ImmediateRequestCoordinator(object result)
        {
            _result = result;
        }

        public Task<T> WaitAsync<T>(string correlationId, TimeSpan timeout, CancellationToken cancellationToken)
        {
            return Task.FromResult((T)_result);
        }

        public void Complete<T>(string correlationId, T response)
        {
        }

        public void Fail(string correlationId, string code, string message)
        {
        }
    }
}
