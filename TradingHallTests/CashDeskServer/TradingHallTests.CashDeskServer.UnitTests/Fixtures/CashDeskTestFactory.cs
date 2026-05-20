using System.Net;
using System.Text.Json;
using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.EmailReceipts;
using CashDeskServer.Api.Models.Messaging;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;

internal sealed class CashDeskTestFactory : WebApplicationFactory<Program>
{
    private readonly string _directoryPath;
    private decimal _lastSubmittedInitialAmount = 100m;

    public CashDeskTestFactory(bool erpUnavailableOnConfirm = false)
    {
        ErpUnavailableOnConfirm = erpUnavailableOnConfirm;
        _directoryPath = Path.Combine(Path.GetTempPath(), "cashdesk-api-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directoryPath);
        DbPath = Path.Combine(_directoryPath, "cashdesk-local.db");
    }

    public string DbPath { get; }
    public bool ErpUnavailable { get; set; }
    public bool ErpUnavailableOnConfirm { get; set; }
    public bool EmailServiceUnavailable { get; set; }
    public SendReceiptEmailRequest? LastEmailRequest { get; private set; }
    public ErpImportOfflineReceiptRequest? LastOfflineImportRequest { get; private set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:CashDeskLocalDb"] = $"Data Source={DbPath}",
                ["Erp:BaseUrl"] = "http://erp-test",
                ["Erp:InternalSharedKey"] = "internal-shared-key",
                ["InternalApi:SharedKey"] = "internal-shared-key",
                ["Sync:Enabled"] = "false",
                ["RabbitMq:Enabled"] = "false",
                ["Sync:MaxTryCount"] = "3",
                ["ProductCache:Enabled"] = "true",
                ["ProductCache:RefreshIntervalSeconds"] = "300",
                ["ProductCache:ErpTimeoutSeconds"] = "1",
                ["ProductCache:AllowOfflineMode"] = "true",
                ["OfflineMode:Enabled"] = "true",
                ["OfflineMode:AllowCash"] = "true",
                ["OfflineMode:AllowCard"] = "true",
                ["OfflineMode:AllowCertificate"] = "false"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<CashDeskLocalDbContext>>();
            services.RemoveAll<CashDeskLocalDbContext>();
            services.AddDbContext<CashDeskLocalDbContext>(options =>
                options.UseSqlite($"Data Source={DbPath}"));

            services.RemoveAll<ErpClient>();
            services.RemoveAll<IEmailReceiptClient>();
            services.RemoveAll<CashDeskServer.Api.State.CashDeskSessionState>();

            services.AddSingleton<CashDeskServer.Api.State.CashDeskSessionState>(sp =>
                new CashDeskServer.Api.State.CashDeskSessionState(sp.GetRequiredService<IHttpContextAccessor>()));
            services.AddSingleton(new ErpClient(new HttpClient(new StubHttpMessageHandler(HandleErpAsync))
            {
                BaseAddress = new Uri("http://erp-test")
            }));
            services.AddSingleton<IEmailReceiptClient>(new TestEmailReceiptClient(this));
        });
    }

    private sealed class TestEmailReceiptClient : IEmailReceiptClient
    {
        private readonly CashDeskTestFactory _factory;

        public TestEmailReceiptClient(CashDeskTestFactory factory)
        {
            _factory = factory;
        }

        public Task<SendReceiptEmailResponse> SendReceiptAsync(
            SendReceiptEmailRequest request,
            CancellationToken cancellationToken)
        {
            _factory.LastEmailRequest = request;

            if (_factory.EmailServiceUnavailable)
            {
                throw new ExternalApiException("Сервис email сейчас недоступен", StatusCodes.Status502BadGateway);
            }

            return Task.FromResult(new SendReceiptEmailResponse
            {
                MessageId = "email-message-test",
                Status = "Sent",
                CustomerEmail = request.CustomerEmail,
                CreatedAt = DateTime.UtcNow,
                SentAt = DateTime.UtcNow,
                AttachmentName = string.Equals(request.DocumentType, EmailDocumentTypes.Invoice, StringComparison.OrdinalIgnoreCase)
                    ? $"invoice_{request.Invoice?.LocalReceiptId}.pdf"
                    : $"receipt_{request.Receipt?.LocalReceiptId}.pdf",
                DocumentType = request.DocumentType
            });
        }
    }

    private async Task<HttpResponseMessage> HandleErpAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri?.AbsolutePath;

        if (path == "/health/live")
        {
            if (ErpUnavailable)
            {
                return await JsonAsync(HttpStatusCode.ServiceUnavailable, new { error = "ERP unavailable" });
            }

            return await JsonAsync(HttpStatusCode.OK, new { status = "Alive" });
        }

        if (path == "/api/auth/cashier-login")
        {
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            var isManager = body.Contains(TestDataFactory.ManagerLogin, StringComparison.OrdinalIgnoreCase);

            return await JsonAsync(HttpStatusCode.OK, new
            {
                accessToken = "token-test",
                expiresAt = DateTime.UtcNow.AddHours(8),
                role = isManager ? "Manager" : "Cashier",
                actorId = isManager ? "2" : "1",
                displayName = isManager ? TestDataFactory.ManagerName : TestDataFactory.CashierName
            });
        }

        if (path == "/api/workstations/ensure")
        {
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            var workstationCode = ReadString(body, "workstationCode") ?? TestDataFactory.WorkstationCode;

            return await JsonAsync(HttpStatusCode.OK, new
            {
                workstationCode,
                queueName = $"cashdesk.{workstationCode}",
                isReady = true
            });
        }

        if (path == "/api/products")
        {
            if (ErpUnavailable)
            {
                return await JsonAsync(HttpStatusCode.ServiceUnavailable, new { error = "ERP unavailable" });
            }

            return await JsonAsync(HttpStatusCode.OK, new[]
            {
                new { id = 1, name = "Молоко", price = 50m, barcode = "4600000000010" },
                new { id = 2, name = "Хлеб", price = 30m, barcode = "4600000000027" }
            });
        }

        if (path == "/api/products/sync")
        {
            if (ErpUnavailable)
            {
                return await JsonAsync(HttpStatusCode.ServiceUnavailable, new { error = "ERP unavailable" });
            }

            return await JsonAsync(HttpStatusCode.OK, new[]
            {
                new
                {
                    id = 1,
                    name = "РњРѕР»РѕРєРѕ",
                    price = 50m,
                    barcode = "4600000000010",
                    unit = "pcs",
                    isWeighted = false,
                    isActive = true,
                    updatedAt = DateTime.UtcNow.AddMinutes(-5)
                },
                new
                {
                    id = 2,
                    name = "РҐР»РµР±",
                    price = 30m,
                    barcode = "4600000000027",
                    unit = "pcs",
                    isWeighted = false,
                    isActive = true,
                    updatedAt = DateTime.UtcNow.AddMinutes(-3)
                }
            });
        }

        if (path is not null && path.StartsWith("/api/products/by-barcode/", StringComparison.Ordinal))
        {
            if (ErpUnavailable)
            {
                return await JsonAsync(HttpStatusCode.ServiceUnavailable, new { error = "ERP unavailable" });
            }

            var barcode = Uri.UnescapeDataString(path["/api/products/by-barcode/".Length..]);
            if (barcode == "4600000000010")
            {
                return await JsonAsync(HttpStatusCode.OK, new
                {
                    id = 1,
                    name = "РњРѕР»РѕРєРѕ",
                    price = 50m,
                    barcode = "4600000000010",
                    unit = "pcs",
                    isWeighted = false,
                    isActive = true,
                    updatedAt = DateTime.UtcNow.AddMinutes(-5)
                });
            }

            if (barcode == "4600000000027")
            {
                return await JsonAsync(HttpStatusCode.OK, new
                {
                    id = 2,
                    name = "РҐР»РµР±",
                    price = 30m,
                    barcode = "4600000000027",
                    unit = "pcs",
                    isWeighted = false,
                    isActive = true,
                    updatedAt = DateTime.UtcNow.AddMinutes(-3)
                });
            }

            return await JsonAsync(HttpStatusCode.NotFound, new { error = $"Product {barcode} not found" });
        }

        if (path == "/api/sales/calculate" || path == "/api/sales/cashdesk/submit")
        {
            if (ErpUnavailable)
            {
                return await JsonAsync(HttpStatusCode.ServiceUnavailable, new { error = "ERP unavailable" });
            }

            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);

            if (body.Contains("999999", StringComparison.Ordinal))
            {
                return await JsonAsync(HttpStatusCode.NotFound, new { error = "Товар не найден" });
            }

            var finalAmount = ReadInitialAmount(body);
            _lastSubmittedInitialAmount = finalAmount;
            if (path == "/api/sales/cashdesk/submit")
            {
                await ApplyReadyEventForSubmittedReceiptAsync(body, finalAmount, cancellationToken);
            }

            return await JsonAsync(HttpStatusCode.OK, new
            {
                receiptId = 1001,
                status = path == "/api/sales/cashdesk/submit" ? "WaitingForLoyalty" : "Calculated",
                finalAmount,
                spentBonuses = 0m,
                earnedBonuses = 5m,
                discountAmount = 0m,
                terminalInfo = path == "/api/sales/cashdesk/submit"
                    ? new { customerName = (string?)null, customerPhone = (string?)null, bonusBalance = 0m, message = "Чек отправлен в ERP, ждём обработку лояльности" }
                    : null,
                couponPrint = (object?)null,
                appliedOfferIds = Array.Empty<int>()
            });
        }

        if (path == "/api/sales/1001")
        {
            if (ErpUnavailable)
            {
                return await JsonAsync(HttpStatusCode.ServiceUnavailable, new { error = "ERP unavailable" });
            }

            return await JsonAsync(HttpStatusCode.OK, new
            {
                id = 1001,
                status = "Calculated",
                initialAmount = _lastSubmittedInitialAmount,
                finalAmount = _lastSubmittedInitialAmount,
                terminalInfoJson = JsonSerializer.Serialize(new
                {
                    customerName = (string?)null,
                    customerPhone = (string?)null,
                    bonusBalance = 0m,
                    message = "Расчёт завершён, можно переходить к оплате"
                }),
                couponPrintJson = (string?)null,
                updatedAt = DateTime.UtcNow
            });
        }

        if (path == "/api/sales/confirm")
        {
            var receiptId = 1001;
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            try
            {
                using var document = JsonDocument.Parse(body);
                if (document.RootElement.TryGetProperty("receiptId", out var receiptIdElement)
                    && receiptIdElement.TryGetInt32(out var value))
                {
                    receiptId = value;
                }
            }
            catch (JsonException)
            {
                receiptId = 1001;
            }

            if (ErpUnavailable || ErpUnavailableOnConfirm)
            {
                return await JsonAsync(HttpStatusCode.ServiceUnavailable, new
                {
                    error = "ERP сейчас недоступна"
                });
            }

            return await JsonAsync(HttpStatusCode.OK, new
            {
                receiptId,
                status = "Confirmed",
                message = "Покупка подтверждена",
                couponPrint = (object?)null,
                couponPrints = Array.Empty<object>()
            });
        }

        if (path == "/api/sales/rollback")
        {
            return await JsonAsync(HttpStatusCode.OK, new
            {
                receiptId = 1001,
                status = "RolledBack",
                message = "Покупка отменена"
            });
        }

        return await JsonAsync(HttpStatusCode.NotFound, new { error = "Метод ERP не найден" });
    }

    private async Task ApplyReadyEventForSubmittedReceiptAsync(
        string json,
        decimal finalAmount,
        CancellationToken cancellationToken)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var localReceiptId = root.TryGetProperty("localReceiptId", out var localReceiptIdElement)
                ? localReceiptIdElement.GetString()
                : null;
            var correlationId = root.TryGetProperty("correlationId", out var correlationIdElement)
                ? correlationIdElement.GetString()
                : null;
            var workstationCode = root.TryGetProperty("workstationCode", out var workstationCodeElement)
                ? workstationCodeElement.GetString() ?? TestDataFactory.WorkstationCode
                : TestDataFactory.WorkstationCode;

            if (string.IsNullOrWhiteSpace(localReceiptId) || string.IsNullOrWhiteSpace(correlationId))
            {
                return;
            }

            var options = new DbContextOptionsBuilder<CashDeskLocalDbContext>()
                .UseSqlite($"Data Source={DbPath}")
                .Options;
            await using var db = new CashDeskLocalDbContext(options);
            var storage = new EfLocalCashDeskStorage(db);
            var receiptEvent = new ErpReceiptUpdatedEvent(
                $"test-ready-{localReceiptId}",
                correlationId,
                2001,
                workstationCode,
                "ReadyForPayment",
                DateTime.UtcNow,
                finalAmount,
                finalAmount,
                0m,
                5m,
                0m,
                null,
                null,
                Array.Empty<int>(),
                null);

            await storage.ApplyReceiptUpdatedEventAsync(receiptEvent, cancellationToken);
            await storage.RegisterReceiptEventAsync(
                receiptEvent.MessageId,
                receiptEvent.CorrelationId,
                localReceiptId,
                cancellationToken);
        }
        catch
        {
            // Это тестовая имитация RabbitMQ. Если она упала, сам сценарий покажет ошибку в проверке.
        }
    }


    private static string? ReadString(string json, string propertyName)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.TryGetProperty(propertyName, out var value)
                ? value.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static decimal ReadInitialAmount(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("initialAmount", out var amount)
                && amount.TryGetDecimal(out var value))
            {
                return value;
            }
        }
        catch (JsonException)
        {
            return 100m;
        }

        return 100m;
    }

    private static Task<HttpResponseMessage> JsonAsync(HttpStatusCode statusCode, object body)
    {
        var json = JsonSerializer.Serialize(body, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return Task.FromResult(StubHttpMessageHandler.Json(statusCode, json));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        try
        {
            if (Directory.Exists(_directoryPath))
            {
                Directory.Delete(_directoryPath, recursive: true);
            }
        }
        catch
        {
            // Временные файлы не должны прятать результат тестов.
        }
    }
}
