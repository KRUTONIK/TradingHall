using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Sync;
using CashDeskServer.Api.Services.Acquiring;
using CashDeskServer.Api.Services.Audit;
using CashDeskServer.Api.Services.Fiscal;
using CashDeskServer.Api.Services.Invoices;
using CashDeskServer.Api.Services.Messaging;
using CashDeskServer.Api.Services.ProductCache;
using CashDeskServer.Api.Services.Sync;
using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddControllers();
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = _ =>
        new BadRequestObjectResult(new { error = "Некорректный запрос" });
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<WorkstationCodeProvider>();
builder.Services.AddSingleton<CashDeskSessionState>();
builder.Services.AddSingleton<IFiscalPrinterService, FiscalPrinterStubService>();
builder.Services.Configure<SyncOptions>(builder.Configuration.GetSection("Sync"));
builder.Services.Configure<ProductCacheOptions>(builder.Configuration.GetSection("ProductCache"));
builder.Services.Configure<OfflineModeOptions>(builder.Configuration.GetSection("OfflineMode"));
builder.Services.AddDbContext<CashDeskLocalDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("CashDeskLocalDb")
        ?? "Data Source=cashdesk-local.db";
    options.UseSqlite(connectionString);
});
builder.Services.AddScoped<ILocalCashDeskStorage, EfLocalCashDeskStorage>();
builder.Services.AddScoped<ICashOperationLogger, CashOperationLogger>();
builder.Services.AddScoped<IInvoiceService, InvoiceService>();
builder.Services.AddScoped<ISyncQueueProcessor, SyncQueueProcessor>();
builder.Services.AddScoped<IProductCacheService, ProductCacheService>();
builder.Services.AddSingleton<IErpAvailabilityService, ErpAvailabilityService>();
builder.Services.Configure<StripeAcquiringOptions>(builder.Configuration.GetSection("Stripe"));
builder.Services.AddScoped<IStripeAcquiringService, StripeAcquiringService>();
builder.Services.Configure<RabbitMqOptions>(builder.Configuration.GetSection("RabbitMq"));
builder.Services.AddScoped<IReceiptUpdateProcessor, ReceiptUpdateProcessor>();
if (builder.Configuration.GetValue("Sync:Enabled", true))
{
    builder.Services.AddHostedService<SyncQueueBackgroundService>();
}
if (builder.Configuration.GetValue("ProductCache:Enabled", true))
{
    builder.Services.AddHostedService<ProductCacheRefreshBackgroundService>();
}
if (builder.Configuration.GetValue("RabbitMq:Enabled", false))
{
    builder.Services.AddHostedService<RabbitMqReceiptUpdateConsumer>();
}

builder.Services.AddHttpClient<ErpClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Erp:BaseUrl"] ?? "http://localhost:8081");
});
builder.Services.AddHttpClient<IEmailReceiptClient, EmailReceiptClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["CashDeskEmailService:BaseUrl"] ?? "http://localhost:8085");
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CashDeskLocalDbContext>();
    var connectionString = db.Database.GetConnectionString() ?? "Data Source=cashdesk-local.db";
    EnsureSqliteDirectoryExists(connectionString);
    await db.Database.EnsureCreatedAsync();
    await EnsureLocalSchemaAsync(db);
}

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/health/live", () => Results.Ok(new { status = "Alive" }));
app.MapGet("/health/ready", async (ErpClient erp, CancellationToken ct) =>
{
    var erpReady = await erp.PingAsync(ct);

    return Results.Ok(new
    {
        status = erpReady ? "Ready" : "Degraded",
        erp = erpReady
    });
});

app.MapGet("/api/payments/stripe/success", (string? session_id) =>
    Results.Ok(new
    {
        message = "Оплата Stripe завершена. Можно вернуться в кассу.",
        sessionId = session_id
    }));

app.MapGet("/api/payments/stripe/cancel", (string? session_id) =>
    Results.Ok(new
    {
        message = "Оплата Stripe отменена или не завершена. Вернитесь в кассу.",
        sessionId = session_id
    }));

app.MapControllers();
app.Run();

static void EnsureSqliteDirectoryExists(string connectionString)
{
    const string key = "Data Source=";
    var start = connectionString.IndexOf(key, StringComparison.OrdinalIgnoreCase);
    if (start < 0)
    {
        return;
    }

    var valueStart = start + key.Length;
    var valueEnd = connectionString.IndexOf(';', valueStart);
    var path = valueEnd < 0
        ? connectionString[valueStart..]
        : connectionString[valueStart..valueEnd];

    path = path.Trim().Trim('"');
    var directory = Path.GetDirectoryName(path);
    if (!string.IsNullOrWhiteSpace(directory))
    {
        Directory.CreateDirectory(directory);
    }
}

static async Task EnsureLocalSchemaAsync(CashDeskLocalDbContext db)
{
    await db.Database.OpenConnectionAsync();
    try
    {
        var columns = await GetTableColumnsAsync(db, "local_receipts");

        await AddColumnIfMissingAsync(
            db,
            columns,
            "SyncStatus",
            "ALTER TABLE local_receipts ADD COLUMN SyncStatus TEXT NOT NULL DEFAULT 'NotRequired'");
        await AddColumnIfMissingAsync(
            db,
            columns,
            "LastSyncError",
            "ALTER TABLE local_receipts ADD COLUMN LastSyncError TEXT NULL");
        await AddColumnIfMissingAsync(
            db,
            columns,
            "SyncedAt",
            "ALTER TABLE local_receipts ADD COLUMN SyncedAt TEXT NULL");
        await AddColumnIfMissingAsync(
            db,
            columns,
            "SyncTryCount",
            "ALTER TABLE local_receipts ADD COLUMN SyncTryCount INTEGER NOT NULL DEFAULT 0");
        await AddColumnIfMissingAsync(
            db,
            columns,
            "CorrelationId",
            "ALTER TABLE local_receipts ADD COLUMN CorrelationId TEXT NULL");
        await AddColumnIfMissingAsync(
            db,
            columns,
            "LastReceiptEventMessageId",
            "ALTER TABLE local_receipts ADD COLUMN LastReceiptEventMessageId TEXT NULL");

        await EnsureLocalInvoicesTableAsync(db);
        await EnsureLocalReceiptPaymentsTableAsync(db);
        await EnsureExternalPaymentsTableAsync(db);
        await EnsureLocalEmailReceiptLogsTableAsync(db);
        await EnsureCashOperationLogsTableAsync(db);
        await EnsureProcessedReceiptEventsTableAsync(db);
        await EnsureCachedProductsTableAsync(db);
        await AddColumnIfMissingAsync(
            db,
            columns,
            "IsOfflineCreated",
            "ALTER TABLE local_receipts ADD COLUMN IsOfflineCreated INTEGER NOT NULL DEFAULT 0");
    }
    finally
    {
        await db.Database.CloseConnectionAsync();
    }
}

static async Task EnsureCachedProductsTableAsync(CashDeskLocalDbContext db)
{
    await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS cached_products (
            Id INTEGER NOT NULL CONSTRAINT PK_cached_products PRIMARY KEY AUTOINCREMENT,
            ErpProductId INTEGER NOT NULL,
            Name TEXT NOT NULL,
            Barcode TEXT NOT NULL,
            Price TEXT NOT NULL,
            Unit TEXT NOT NULL DEFAULT 'pcs',
            IsWeighted INTEGER NOT NULL DEFAULT 0,
            IsActive INTEGER NOT NULL DEFAULT 1,
            UpdatedAt TEXT NOT NULL,
            CachedAt TEXT NOT NULL
        );
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE UNIQUE INDEX IF NOT EXISTS IX_cached_products_Barcode
        ON cached_products (Barcode);
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE UNIQUE INDEX IF NOT EXISTS IX_cached_products_ErpProductId
        ON cached_products (ErpProductId);
        """);
}

static async Task EnsureProcessedReceiptEventsTableAsync(CashDeskLocalDbContext db)
{
    await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS processed_receipt_events (
            Id INTEGER NOT NULL CONSTRAINT PK_processed_receipt_events PRIMARY KEY AUTOINCREMENT,
            MessageId TEXT NOT NULL,
            CorrelationId TEXT NULL,
            LocalReceiptId TEXT NULL,
            ProcessedAt TEXT NOT NULL
        );
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE UNIQUE INDEX IF NOT EXISTS IX_processed_receipt_events_MessageId
        ON processed_receipt_events (MessageId);
        """);
}

static async Task EnsureLocalEmailReceiptLogsTableAsync(CashDeskLocalDbContext db)
{
    await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS local_email_receipt_logs (
            Id INTEGER NOT NULL CONSTRAINT PK_local_email_receipt_logs PRIMARY KEY AUTOINCREMENT,
            LocalReceiptId TEXT NOT NULL,
            CustomerEmail TEXT NOT NULL,
            DocumentType TEXT NOT NULL DEFAULT 'Receipt',
            AttachmentFileName TEXT NULL,
            MessageId TEXT NULL,
            Status TEXT NOT NULL,
            ErrorMessage TEXT NULL,
            CreatedAt TEXT NOT NULL,
            SentAt TEXT NULL
        );
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE INDEX IF NOT EXISTS IX_local_email_receipt_logs_LocalReceiptId
        ON local_email_receipt_logs (LocalReceiptId);
        """);

    var columns = await GetTableColumnsAsync(db, "local_email_receipt_logs");
    await AddColumnIfMissingAsync(
        db,
        columns,
        "DocumentType",
        "ALTER TABLE local_email_receipt_logs ADD COLUMN DocumentType TEXT NOT NULL DEFAULT 'Receipt'");
    await AddColumnIfMissingAsync(
        db,
        columns,
        "AttachmentFileName",
        "ALTER TABLE local_email_receipt_logs ADD COLUMN AttachmentFileName TEXT NULL");
}

static async Task EnsureLocalReceiptPaymentsTableAsync(CashDeskLocalDbContext db)
{
    await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS local_receipt_payments (
            Id INTEGER NOT NULL CONSTRAINT PK_local_receipt_payments PRIMARY KEY AUTOINCREMENT,
            LocalReceiptId TEXT NOT NULL,
            PaymentType TEXT NOT NULL,
            CertificateCode TEXT NULL,
            Amount TEXT NOT NULL,
            ReceivedAmount TEXT NULL,
            ChangeAmount TEXT NULL,
            BurnedAmount TEXT NULL,
            PaidAt TEXT NOT NULL,
            CONSTRAINT FK_local_receipt_payments_local_receipts_LocalReceiptId
                FOREIGN KEY (LocalReceiptId) REFERENCES local_receipts (LocalReceiptId) ON DELETE CASCADE
        );
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE INDEX IF NOT EXISTS IX_local_receipt_payments_LocalReceiptId
        ON local_receipt_payments (LocalReceiptId);
        """);

    var columns = await GetTableColumnsAsync(db, "local_receipt_payments");
    await AddColumnIfMissingAsync(
        db,
        columns,
        "CertificateCode",
        "ALTER TABLE local_receipt_payments ADD COLUMN CertificateCode TEXT NULL");
    await AddColumnIfMissingAsync(
        db,
        columns,
        "ReceivedAmount",
        "ALTER TABLE local_receipt_payments ADD COLUMN ReceivedAmount TEXT NULL");
    await AddColumnIfMissingAsync(
        db,
        columns,
        "ChangeAmount",
        "ALTER TABLE local_receipt_payments ADD COLUMN ChangeAmount TEXT NULL");
    await AddColumnIfMissingAsync(
        db,
        columns,
        "BurnedAmount",
        "ALTER TABLE local_receipt_payments ADD COLUMN BurnedAmount TEXT NULL");
    await AddColumnIfMissingAsync(
        db,
        columns,
        "ExternalProvider",
        "ALTER TABLE local_receipt_payments ADD COLUMN ExternalProvider TEXT NULL");
    await AddColumnIfMissingAsync(
        db,
        columns,
        "ExternalPaymentId",
        "ALTER TABLE local_receipt_payments ADD COLUMN ExternalPaymentId TEXT NULL");
}

static async Task EnsureExternalPaymentsTableAsync(CashDeskLocalDbContext db)
{
    await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS external_payments (
            Id INTEGER NOT NULL CONSTRAINT PK_external_payments PRIMARY KEY AUTOINCREMENT,
            LocalReceiptId TEXT NOT NULL,
            Provider TEXT NOT NULL,
            ProviderPaymentId TEXT NOT NULL,
            ProviderPaymentIntentId TEXT NULL,
            Status TEXT NOT NULL,
            Amount TEXT NOT NULL,
            Currency TEXT NOT NULL,
            ConfirmationUrl TEXT NULL,
            CreatedAt TEXT NOT NULL,
            UpdatedAt TEXT NOT NULL,
            PaidAt TEXT NULL,
            LastError TEXT NULL,
            CONSTRAINT FK_external_payments_local_receipts_LocalReceiptId
                FOREIGN KEY (LocalReceiptId) REFERENCES local_receipts (LocalReceiptId) ON DELETE CASCADE
        );
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE INDEX IF NOT EXISTS IX_external_payments_LocalReceiptId
        ON external_payments (LocalReceiptId);
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE UNIQUE INDEX IF NOT EXISTS IX_external_payments_ProviderPaymentId
        ON external_payments (ProviderPaymentId);
        """);

    var columns = await GetTableColumnsAsync(db, "external_payments");
    await AddColumnIfMissingAsync(
        db,
        columns,
        "ProviderPaymentIntentId",
        "ALTER TABLE external_payments ADD COLUMN ProviderPaymentIntentId TEXT NULL");
}

static async Task EnsureLocalInvoicesTableAsync(CashDeskLocalDbContext db)
{
    await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS local_invoices (
            Id INTEGER NOT NULL CONSTRAINT PK_local_invoices PRIMARY KEY AUTOINCREMENT,
            InvoiceNumber TEXT NOT NULL,
            LocalReceiptId TEXT NOT NULL,
            ErpReceiptId INTEGER NOT NULL,
            ShiftId TEXT NOT NULL,
            CustomerPhone TEXT NULL,
            CashierName TEXT NULL,
            WorkstationCode TEXT NOT NULL,
            TotalAmount TEXT NOT NULL,
            CreatedAt TEXT NOT NULL,
            PrintedAt TEXT NULL,
            Status TEXT NOT NULL,
            InvoiceText TEXT NOT NULL
        );
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE UNIQUE INDEX IF NOT EXISTS IX_local_invoices_InvoiceNumber
        ON local_invoices (InvoiceNumber);
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE UNIQUE INDEX IF NOT EXISTS IX_local_invoices_LocalReceiptId
        ON local_invoices (LocalReceiptId);
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE INDEX IF NOT EXISTS IX_local_invoices_ShiftId
        ON local_invoices (ShiftId);
        """);
}

static async Task EnsureCashOperationLogsTableAsync(CashDeskLocalDbContext db)
{
    await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS cash_operation_logs (
            Id INTEGER NOT NULL CONSTRAINT PK_cash_operation_logs PRIMARY KEY AUTOINCREMENT,
            OperationId TEXT NOT NULL,
            ShiftId TEXT NULL,
            LocalReceiptId TEXT NULL,
            OperationType TEXT NOT NULL,
            ActorLogin TEXT NULL,
            ActorName TEXT NULL,
            ActorRole TEXT NULL,
            WorkstationCode TEXT NULL,
            Description TEXT NOT NULL,
            DetailsJson TEXT NULL,
            CreatedAt TEXT NOT NULL
        );
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE UNIQUE INDEX IF NOT EXISTS IX_cash_operation_logs_OperationId
        ON cash_operation_logs (OperationId);
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE INDEX IF NOT EXISTS IX_cash_operation_logs_CreatedAt
        ON cash_operation_logs (CreatedAt);
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE INDEX IF NOT EXISTS IX_cash_operation_logs_OperationType
        ON cash_operation_logs (OperationType);
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE INDEX IF NOT EXISTS IX_cash_operation_logs_ShiftId
        ON cash_operation_logs (ShiftId);
        """);

    await db.Database.ExecuteSqlRawAsync("""
        CREATE INDEX IF NOT EXISTS IX_cash_operation_logs_LocalReceiptId
        ON cash_operation_logs (LocalReceiptId);
        """);
}

static async Task<HashSet<string>> GetTableColumnsAsync(CashDeskLocalDbContext db, string tableName)
{
    var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var connection = db.Database.GetDbConnection();
    using var command = connection.CreateCommand();
    command.CommandText = $"PRAGMA table_info({tableName})";

    using var reader = await command.ExecuteReaderAsync();
    while (await reader.ReadAsync())
    {
        columns.Add(reader.GetString(1));
    }

    return columns;
}

static async Task AddColumnIfMissingAsync(
    CashDeskLocalDbContext db,
    HashSet<string> columns,
    string columnName,
    string sql)
{
    if (columns.Contains(columnName))
    {
        return;
    }

    await db.Database.ExecuteSqlRawAsync(sql);
    columns.Add(columnName);
}

public partial class Program
{
}
