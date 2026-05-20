using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Common.Exceptions;
using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using TradingHallERP.Api.Controllers;
using TradingHallERP.Domain.Entities;
using TradingHallERP.Infrastructure.Persistence;
using TradingHallERP.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Text.Json;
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

    [Fact]
    public void Product_ShouldHaveBarcodeAndUniqueIndex()
    {
        using var db = CreateDb();

        var index = db.Model.FindEntityType(typeof(Product))!
            .GetIndexes()
            .SingleOrDefault(x => x.Properties.Any(p => p.Name == nameof(Product.Barcode)));

        Assert.NotNull(index);
        Assert.True(index!.IsUnique);
    }

    [Fact]
    public async Task ProductsController_GetByBarcode_WhenProductExists_ShouldReturnProduct()
    {
        await using var db = CreateDb();
        db.Products.Add(new Product
        {
            Id = 1,
            Name = "Молоко",
            Barcode = "100000000001",
            CategoryId = 1,
            Price = 95m,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        var controller = CreateProductsController(db);

        var result = await controller.GetByBarcode("100000000001", CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var product = Assert.IsType<Product>(ok.Value);
        Assert.Equal("Молоко", product.Name);
        Assert.Equal("100000000001", product.Barcode);
    }

    [Fact]
    public async Task ProductsController_GetByBarcode_WhenProductDoesNotExist_ShouldReturnNotFound()
    {
        await using var db = CreateDb();
        var controller = CreateProductsController(db);

        var result = await controller.GetByBarcode("unknown", CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task ProductsController_GetForSync_WhenInternalKeyIsValid_ShouldReturnProductsForCache()
    {
        await using var db = CreateDb();
        db.Products.Add(new Product
        {
            Id = 1,
            Name = "РњРѕР»РѕРєРѕ",
            Barcode = "100000000001",
            CategoryId = 1,
            Price = 95m,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var controller = CreateProductsController(db);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        controller.ControllerContext.HttpContext.Request.Headers["X-Internal-Key"] = "internal-shared-key";

        var result = await controller.GetForSync(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(ok.Value);
        var payload = JsonSerializer.Serialize(ok.Value);
        Assert.Contains("100000000001", payload, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ValidateGiftCertificate_ShouldReturnCreditedAmountAndBurnAmount()
    {
        await using var db = CreateDb();
        db.GiftCertificates.Add(CreateCertificate("CERT-1000", 1000m));
        await db.SaveChangesAsync();
        var service = new GiftCertificateService(db);

        var result = await service.ValidateAsync(
            new ValidateGiftCertificateRequest("CERT-1000", 700m),
            CancellationToken.None);

        Assert.True(result.IsValid);
        Assert.Equal(700m, result.CreditedAmount);
        Assert.Equal(300m, result.WillBurnAmount);
        Assert.Contains("сгорит", result.Message);
    }

    [Fact]
    public async Task ValidateGiftCertificate_WhenNotExists_ShouldThrow()
    {
        await using var db = CreateDb();
        var service = new GiftCertificateService(db);

        var ex = await Assert.ThrowsAsync<ValidationExceptionEx>(() =>
            service.ValidateAsync(new ValidateGiftCertificateRequest("missing", 100m), CancellationToken.None));

        Assert.Equal("Сертификат не найден", ex.Message);
    }

    [Fact]
    public async Task ValidateGiftCertificate_WhenAlreadyUsed_ShouldThrow()
    {
        await using var db = CreateDb();
        db.GiftCertificates.Add(CreateCertificate("CERT-USED", 1000m, "Used"));
        await db.SaveChangesAsync();
        var service = new GiftCertificateService(db);

        var ex = await Assert.ThrowsAsync<ValidationExceptionEx>(() =>
            service.ValidateAsync(new ValidateGiftCertificateRequest("CERT-USED", 100m), CancellationToken.None));

        Assert.Equal("Сертификат уже использован", ex.Message);
    }

    [Fact]
    public async Task RedeemGiftCertificate_ShouldMarkCertificateUsedAndBurnRest()
    {
        await using var db = CreateDb();
        db.GiftCertificates.Add(CreateCertificate("CERT-1000", 1000m));
        await db.SaveChangesAsync();
        var service = new GiftCertificateService(db);

        var result = await service.RedeemAsync(
            new RedeemGiftCertificateRequest("CERT-1000", 700m, "receipt-1"),
            CancellationToken.None);

        Assert.Equal("Used", result.Status);
        Assert.Equal(0m, result.Balance);
        Assert.Equal("receipt-1", result.LastReceiptId);
        Assert.NotNull(result.UsedAt);
    }

    private static ErpDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ErpDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ErpDbContext(options);
    }

    private static ProductsController CreateProductsController(ErpDbContext db)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["InternalApi:SharedKey"] = "internal-shared-key"
            })
            .Build();

        return new ProductsController(db, configuration);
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
