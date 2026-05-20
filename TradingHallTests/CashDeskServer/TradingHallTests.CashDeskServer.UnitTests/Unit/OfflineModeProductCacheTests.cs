using System.Net;
using System.Text.Json;
using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Controllers;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Sync;
using CashDeskServer.Api.Services.ProductCache;
using CashDeskServer.Api.Services.Sync;
using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Unit;

public sealed class OfflineModeProductCacheTests
{
    [Fact]
    public async Task RefreshProductsFromErpAsync_ShouldStoreProductsInLocalCache()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var service = CreateProductCacheService(db, HandleOnlineErpAsync);

        var result = await service.RefreshProductsFromErpAsync(CancellationToken.None);

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(2, result.ActiveCount);

        var cached = await db.CachedProducts
            .AsNoTracking()
            .OrderBy(x => x.ErpProductId)
            .ToListAsync();

        Assert.Equal(2, cached.Count);
        Assert.Equal("4600000000010", cached[0].Barcode);
        Assert.Equal("4600000000027", cached[1].Barcode);
        Assert.All(cached, product => Assert.True(product.IsActive));
    }

    [Fact]
    public async Task Status_WhenErpUnavailable_ShouldReturnOfflineModeAndCacheCount()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var cache = CreateProductCacheService(db, HandleOnlineErpAsync);
        await cache.UpsertProductAsync(new ErpProductDto(1, "Milk", 50m, "4600000000010"), CancellationToken.None);

        var controller = CreateController(
            storage,
            cache,
            new StaticErpAvailabilityService(false));

        var result = await controller.Status(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var status = Assert.IsType<CashDeskStatusResponse>(ok.Value);
        Assert.Equal("Offline", status.Mode);
        Assert.False(status.ErpAvailable);
        Assert.Equal(1, status.CachedProductsCount);
        Assert.NotNull(status.LastProductCacheUpdateAt);
    }

    [Fact]
    public async Task AddItemByBarcode_WhenErpUnavailable_ShouldUseLocalCache()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftAsync(storage);
        var cache = CreateProductCacheService(db, HandleOnlineErpAsync);
        await cache.UpsertProductAsync(new ErpProductDto(1, "Milk", 50m, "4600000000010"), CancellationToken.None);

        var controller = CreateController(
            storage,
            cache,
            new StaticErpAvailabilityService(false));

        var result = await controller.AddItemByBarcode(
            receipt.LocalReceiptId,
            TestDataFactory.CreateAddItemByBarcodeRequest("4600000000010", 1m),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var updated = Assert.IsType<LocalReceipt>(ok.Value);
        var item = Assert.Single(updated.Items);
        Assert.Equal(1, item.ProductId);
        Assert.Equal(1m, item.Quantity);
        Assert.Equal(50m, item.Price);
    }

    [Fact]
    public async Task AddItemByBarcode_WhenErpUnavailableAndProductMissing_ShouldReturnNotFound()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftAsync(storage);
        var cache = CreateProductCacheService(db, HandleOnlineErpAsync);

        var controller = CreateController(
            storage,
            cache,
            new StaticErpAvailabilityService(false));

        var result = await controller.AddItemByBarcode(
            receipt.LocalReceiptId,
            TestDataFactory.CreateAddItemByBarcodeRequest("999999999999", 1m),
            CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
        Assert.False(string.IsNullOrWhiteSpace(AssertHelper.GetError(result)));
    }

    [Fact]
    public async Task CalculateDraft_WhenErpUnavailable_ShouldPrepareOfflineReceipt()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);

        var controller = CreateController(
            storage,
            new DisabledProductCacheService(),
            new StaticErpAvailabilityService(false));

        var result = await controller.CalculateDraft(receipt.LocalReceiptId, cancellationToken: CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<SendReceiptToErpResponse>(ok.Value);
        Assert.True(response.Receipt.IsOfflineCreated);
        Assert.Equal("ReadyForPayment", response.Receipt.Status);
        Assert.Equal(response.Receipt.InitialAmount, response.Receipt.FinalAmount);
        Assert.Equal("Pending", response.Receipt.SyncStatus);
        Assert.Equal(0, response.Receipt.ErpReceiptId);
    }

    [Fact]
    public async Task Pay_WhenOfflineReceiptUsesGiftCertificate_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);

        var controller = CreateController(
            storage,
            new DisabledProductCacheService(),
            new StaticErpAvailabilityService(false));

        await controller.CalculateDraft(receipt.LocalReceiptId, cancellationToken: CancellationToken.None);

        var result = await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "GiftCertificate", 100m, "CERT-1000"),
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Contains("offline", AssertHelper.GetError(badRequest), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ConfirmPaid_WhenOfflineReceiptProcessedAfterErpRestored_ShouldImportAndSync()
    {
        using var scope = new LocalDbTestScope();

        string? importedLocalReceiptId = null;

        await using (var db = scope.CreateDbContext())
        {
            var storage = scope.CreateStorage(db);
            var receipt = await CreateDraftWithItemAsync(storage);
            var controller = CreateController(
                storage,
                new DisabledProductCacheService(),
                new StaticErpAvailabilityService(false));

            await controller.CalculateDraft(receipt.LocalReceiptId, cancellationToken: CancellationToken.None);
            await controller.Pay(
                TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 100m),
                CancellationToken.None);

            var confirm = await controller.ConfirmPaid(
                TestDataFactory.CreateConfirmPaidRequest(receipt.LocalReceiptId),
                CancellationToken.None);

            var accepted = Assert.IsType<ObjectResult>(confirm);
            Assert.Equal(202, accepted.StatusCode);
        }

        await using (var db = scope.CreateDbContext())
        {
            var storage = scope.CreateStorage(db);
            var processor = CreateSyncProcessor(
                db,
                storage,
                async (request, _) =>
                {
                    if (request.RequestUri?.AbsolutePath == "/api/sales/cashdesk/offline-import")
                    {
                        var body = request.Content is null
                            ? string.Empty
                            : await request.Content.ReadAsStringAsync();
                        var payload = JsonSerializer.Deserialize<ErpImportOfflineReceiptRequest>(
                            body,
                            new JsonSerializerOptions(JsonSerializerDefaults.Web));
                        importedLocalReceiptId = payload?.LocalReceiptId;

                        return StubHttpMessageHandler.Json(
                            HttpStatusCode.OK,
                            """
                            {
                              "receiptId": 3001,
                              "status": "Confirmed",
                              "message": "Offline receipt imported"
                            }
                            """);
                    }

                    return StubHttpMessageHandler.Json(HttpStatusCode.NotFound, """{"error":"not found"}""");
                });

            var result = await processor.ProcessPendingAsync(CancellationToken.None);

            Assert.Equal(1, result.ProcessedCount);
            Assert.Equal(1, result.CompletedCount);
        }

        await using (var db = scope.CreateDbContext())
        {
            var storage = scope.CreateStorage(db);
            var receipt = await db.LocalReceipts
                .AsNoTracking()
                .OrderByDescending(x => x.CreatedAt)
                .FirstAsync();
            var updated = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);

            Assert.NotNull(updated);
            Assert.Equal(receipt.LocalReceiptId, importedLocalReceiptId);
            Assert.Equal("Confirmed", updated!.Status);
            Assert.Equal("Synced", updated.SyncStatus);
            Assert.Equal(3001, updated.ErpReceiptId);
            Assert.NotNull(updated.SyncedAt);
        }
    }

    [Fact]
    public async Task ProcessPending_WhenOfflineImportReturnsValidationError_ShouldKeepReceiptCompletedAndExposeDiagnostics()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateDraftWithItemAsync(storage);
        await storage.MarkReceiptReadyForOfflinePaymentAsync(receipt.LocalReceiptId, "offline calculation", CancellationToken.None);
        await storage.UpdateReceiptPaymentAsync(receipt.LocalReceiptId, "Cash", 100m, CancellationToken.None);
        await storage.MarkReceiptCompletedOfflineAsync(receipt.LocalReceiptId, "pending import", CancellationToken.None);
        var payload = new ErpImportOfflineReceiptRequest(
            "POS",
            100m,
            100m,
            TestDataFactory.WorkstationCode,
            [new CashItemRequest(999, 2m, 50m, "Unknown", "missing")],
            receipt.LocalReceiptId,
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            receipt.ShiftId,
            PaymentType: "Cash",
            PaidAmount: 100m,
            PaidAt: DateTime.UtcNow,
            Payments: [new ErpReceiptPaymentRequest("Cash", 100m, DateTime.UtcNow)],
            IsOfflineReceipt: true,
            LoyaltyApplied: false,
            CreatedAt: receipt.CreatedAt,
            CorrelationId: "corr-offline-error");
        await storage.AddSyncQueueItemAsync(
            receipt.LocalReceiptId,
            "SubmitOfflineReceipt",
            JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
            null,
            CancellationToken.None);
        var processor = CreateSyncProcessor(
            db,
            storage,
            (_, _) => Task.FromResult(StubHttpMessageHandler.Json(
                HttpStatusCode.BadRequest,
                """
                {
                  "success": false,
                  "message": "Товар не найден в ERP при импорте offline-чека: productId=999, barcode=missing"
                }
                """)));

        var result = await processor.ProcessPendingAsync(CancellationToken.None);

        Assert.Equal(1, result.ProcessedCount);
        Assert.Equal(0, result.CompletedCount);
        Assert.Equal(1, result.FailedCount);
        Assert.Equal(0, result.SuccessCount);
        var error = Assert.Single(result.Errors!);
        Assert.Equal(receipt.LocalReceiptId, error.LocalReceiptId);
        Assert.Contains("Товар не найден", error.LastError);

        var updated = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);
        Assert.NotNull(updated);
        Assert.Equal("CompletedOffline", updated!.Status);
        Assert.Equal("Pending", updated.SyncStatus);
        Assert.Contains("Товар не найден", updated.LastSyncError);
    }

    private static ProductCacheService CreateProductCacheService(
        CashDeskLocalDbContext db,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
    {
        var erpClient = new ErpClient(new HttpClient(new StubHttpMessageHandler(handler))
        {
            BaseAddress = new Uri("http://erp.test")
        });
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["InternalApi:SharedKey"] = "internal-shared-key"
            })
            .Build();

        return new ProductCacheService(
            db,
            erpClient,
            configuration,
            new StaticOptionsMonitor<ProductCacheOptions>(new ProductCacheOptions
            {
                Enabled = true,
                AllowOfflineMode = true,
                ErpTimeoutSeconds = 1
            }));
    }

    private static CashController CreateController(
        ILocalCashDeskStorage storage,
        IProductCacheService productCacheService,
        IErpAvailabilityService availabilityService)
    {
        var erpClient = new ErpClient(new HttpClient(new StubHttpMessageHandler(HandleOnlineErpAsync))
        {
            BaseAddress = new Uri("http://erp.test")
        });
        var session = CreateLoggedSession();
        var configuration = new ConfigurationBuilder().Build();

        return new CashController(
            erpClient,
            session,
            storage,
            new WorkstationCodeProvider(configuration),
            productCacheService: productCacheService,
            erpAvailabilityService: availabilityService,
            offlineModeOptions: Options.Create(new OfflineModeOptions
            {
                Enabled = true,
                AllowCash = true,
                AllowCard = true,
                AllowCertificate = false
            }),
            productCacheOptions: Options.Create(new ProductCacheOptions
            {
                Enabled = true,
                AllowOfflineMode = true,
                ErpTimeoutSeconds = 1
            }));
    }

    private static SyncQueueProcessor CreateSyncProcessor(
        CashDeskLocalDbContext db,
        ILocalCashDeskStorage storage,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
    {
        var erpClient = new ErpClient(new HttpClient(new StubHttpMessageHandler(handler))
        {
            BaseAddress = new Uri("http://erp.test")
        });
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["InternalApi:SharedKey"] = "internal-shared-key"
            })
            .Build();

        return new SyncQueueProcessor(
            db,
            storage,
            erpClient,
            new CashDeskSessionState(),
            Options.Create(new SyncOptions { MaxTryCount = 3 }),
            configuration: configuration);
    }

    private static CashDeskSessionState CreateLoggedSession()
    {
        var session = new CashDeskSessionState();
        session.SetCashier("token-test", TestDataFactory.CashierLogin, TestDataFactory.CashierName);
        session.SetWorkstation(TestDataFactory.WorkstationCode);
        return session;
    }

    private static async Task<CashDeskServer.Api.Models.Shifts.CashShift> OpenShiftAsync(ILocalCashDeskStorage storage)
    {
        return await storage.OpenShiftAsync(
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);
    }

    private static async Task<LocalReceipt> CreateDraftAsync(ILocalCashDeskStorage storage)
    {
        var shift = await OpenShiftAsync(storage);
        return await storage.CreateDraftReceiptAsync(
            TestDataFactory.CreateDraftReceiptRequest(),
            shift.ShiftId,
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);
    }

    private static async Task<LocalReceipt> CreateDraftWithItemAsync(ILocalCashDeskStorage storage)
    {
        var receipt = await CreateDraftAsync(storage);
        return await storage.AddDraftItemAsync(
            receipt.LocalReceiptId,
            new ErpProductDto(1, "Milk", 50m, "4600000000010"),
            2m,
            CancellationToken.None);
    }

    private static Task<HttpResponseMessage> HandleOnlineErpAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        return request.RequestUri?.AbsolutePath switch
        {
            "/api/products/sync" => Task.FromResult(StubHttpMessageHandler.Json(
                HttpStatusCode.OK,
                """
                [
                  {
                    "id": 1,
                    "name": "Milk",
                    "barcode": "4600000000010",
                    "price": 50.0,
                    "unit": "pcs",
                    "isWeighted": false,
                    "isActive": true,
                    "updatedAt": "2026-05-19T10:00:00Z"
                  },
                  {
                    "id": 2,
                    "name": "Bread",
                    "barcode": "4600000000027",
                    "price": 30.0,
                    "unit": "pcs",
                    "isWeighted": false,
                    "isActive": true,
                    "updatedAt": "2026-05-19T10:05:00Z"
                  }
                ]
                """)),
            _ => Task.FromResult(StubHttpMessageHandler.Json(HttpStatusCode.OK, "{}"))
        };
    }

    private sealed class StaticErpAvailabilityService : IErpAvailabilityService
    {
        private readonly bool _available;
        private readonly DateTime _checkedAt = DateTime.UtcNow;

        public StaticErpAvailabilityService(bool available)
        {
            _available = available;
        }

        public Task<bool> IsErpAvailableAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(_available);
        }

        public Task<string> GetCurrentModeAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(_available ? "Online" : "Offline");
        }

        public ErpAvailabilitySnapshot GetSnapshot()
        {
            return new ErpAvailabilitySnapshot(_available, _checkedAt, _available ? "Online" : "Offline");
        }
    }

    private sealed class StaticOptionsMonitor<T> : IOptionsMonitor<T>
        where T : class
    {
        public StaticOptionsMonitor(T currentValue)
        {
            CurrentValue = currentValue;
        }

        public T CurrentValue { get; }

        public T Get(string? name)
        {
            return CurrentValue;
        }

        public IDisposable? OnChange(Action<T, string?> listener)
        {
            return new NoopDisposable();
        }
    }

    private sealed class NoopDisposable : IDisposable
    {
        public void Dispose()
        {
        }
    }
}
