using TradingHallERP.Application.Abstractions;
using TradingHallERP.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace TradingHallERP.Infrastructure.Persistence;

public sealed class ErpDbSeeder
{
    private readonly ErpDbContext _dbContext;
    private readonly IPasswordHasher _passwordHasher;

    public ErpDbSeeder(ErpDbContext dbContext, IPasswordHasher passwordHasher)
    {
        _dbContext = dbContext;
        _passwordHasher = passwordHasher;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await _dbContext.Database.EnsureCreatedAsync(cancellationToken);
        await EnsureProductsBarcodeColumnAsync(cancellationToken);
        await EnsureGiftCertificatesTableAsync(cancellationToken);
        await EnsureOfflineReceiptColumnsAsync(cancellationToken);
        await EnsureReceiptPaymentsTableAsync(cancellationToken);

        if (!await _dbContext.Cashiers.AnyAsync(cancellationToken))
        {
            _dbContext.Cashiers.AddRange(
                new Cashier
                {
                    Name = "Кассир 1",
                    Login = "cashier",
                    PasswordHash = _passwordHasher.Hash("cashier123"),
                    Role = "Cashier",
                    CreatedAt = DateTime.UtcNow
                },
                new Cashier
                {
                    Name = "Менеджер 1",
                    Login = "manager",
                    PasswordHash = _passwordHasher.Hash("manager123"),
                    Role = "Manager",
                    CreatedAt = DateTime.UtcNow
                });
        }

        if (!await _dbContext.Categories.AnyAsync(cancellationToken))
        {
            var dairy = new Category { Name = "Молочные продукты", CreatedAt = DateTime.UtcNow };
            var bakery = new Category { Name = "Выпечка", CreatedAt = DateTime.UtcNow };

            _dbContext.Categories.AddRange(dairy, bakery);
            await _dbContext.SaveChangesAsync(cancellationToken);

            _dbContext.Products.AddRange(
                new Product { Name = "Молоко 3.2%", Barcode = "100000000001", CategoryId = dairy.Id, Price = 95m, CreatedAt = DateTime.UtcNow },
                new Product { Name = "Сыр", Barcode = "100000000003", CategoryId = dairy.Id, Price = 320m, CreatedAt = DateTime.UtcNow },
                new Product { Name = "Хлеб", Barcode = "100000000002", CategoryId = bakery.Id, Price = 55m, CreatedAt = DateTime.UtcNow },
                new Product { Name = "Круассан", Barcode = "100000000004", CategoryId = bakery.Id, Price = 120m, CreatedAt = DateTime.UtcNow });
        }

        await EnsureSeedProductBarcodesAsync(cancellationToken);

        if (!await _dbContext.GiftCertificates.AnyAsync(cancellationToken))
        {
            _dbContext.GiftCertificates.AddRange(
                CreateGiftCertificate("CERT-1000", 1000m),
                CreateGiftCertificate("CERT-500", 500m),
                CreateGiftCertificate("CERT-3000", 3000m));
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureProductsBarcodeColumnAsync(CancellationToken cancellationToken)
    {
        var providerName = _dbContext.Database.ProviderName ?? string.Empty;
        if (!_dbContext.Database.IsRelational()
            || !providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        await _dbContext.Database.ExecuteSqlRawAsync(
            """
            ALTER TABLE products
            ADD COLUMN IF NOT EXISTS "Barcode" character varying(100) NULL;
            """,
            cancellationToken);

        await _dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_products_Barcode"
            ON products ("Barcode");
            """,
            cancellationToken);
    }

    private async Task EnsureSeedProductBarcodesAsync(CancellationToken cancellationToken)
    {
        var products = await _dbContext.Products.ToListAsync(cancellationToken);
        SetBarcode(products, "Молоко 3.2%", "100000000001");
        SetBarcode(products, "Хлеб", "100000000002");
        SetBarcode(products, "Сыр", "100000000003");
        SetBarcode(products, "Круассан", "100000000004");
    }

    private static void SetBarcode(List<Product> products, string name, string barcode)
    {
        var product = products.FirstOrDefault(x => x.Name == name);
        if (product is not null && string.IsNullOrWhiteSpace(product.Barcode))
        {
            product.Barcode = barcode;
        }
    }

    private async Task EnsureGiftCertificatesTableAsync(CancellationToken cancellationToken)
    {
        var providerName = _dbContext.Database.ProviderName ?? string.Empty;
        if (!_dbContext.Database.IsRelational()
            || !providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        await _dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS gift_certificates (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY,
                "Code" character varying(64) NOT NULL,
                "InitialAmount" numeric(10,2) NOT NULL,
                "Balance" numeric(10,2) NOT NULL,
                "Status" character varying(32) NOT NULL,
                "CreatedAt" timestamp with time zone NOT NULL,
                "UsedAt" timestamp with time zone NULL,
                "LastReceiptId" character varying(100) NULL,
                CONSTRAINT "PK_gift_certificates" PRIMARY KEY ("Id")
            );
            """,
            cancellationToken);

        await _dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_gift_certificates_Code"
            ON gift_certificates ("Code");
            """,
            cancellationToken);
    }

    private async Task EnsureOfflineReceiptColumnsAsync(CancellationToken cancellationToken)
    {
        var providerName = _dbContext.Database.ProviderName ?? string.Empty;
        if (!_dbContext.Database.IsRelational()
            || !providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        await _dbContext.Database.ExecuteSqlRawAsync(
            """
            ALTER TABLE receipts
            ADD COLUMN IF NOT EXISTS "IsOfflineReceipt" boolean NOT NULL DEFAULT FALSE;
            """,
            cancellationToken);

        await _dbContext.Database.ExecuteSqlRawAsync(
            """
            ALTER TABLE receipts
            ADD COLUMN IF NOT EXISTS "LoyaltyApplied" boolean NOT NULL DEFAULT TRUE;
            """,
            cancellationToken);

        await _dbContext.Database.ExecuteSqlRawAsync(
            """
            ALTER TABLE receipts
            ADD COLUMN IF NOT EXISTS "SourceLocalReceiptId" character varying(100) NULL;
            """,
            cancellationToken);

        await _dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_receipts_SourceLocalReceiptId"
            ON receipts ("SourceLocalReceiptId")
            WHERE "SourceLocalReceiptId" IS NOT NULL;
            """,
            cancellationToken);
    }

    private async Task EnsureReceiptPaymentsTableAsync(CancellationToken cancellationToken)
    {
        var providerName = _dbContext.Database.ProviderName ?? string.Empty;
        if (!_dbContext.Database.IsRelational()
            || !providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        await _dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS receipt_payments (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY,
                "ReceiptId" integer NOT NULL,
                "PaymentType" character varying(32) NOT NULL,
                "Amount" numeric(10,2) NOT NULL,
                "PaidAt" timestamp with time zone NOT NULL,
                "CertificateCode" character varying(64) NULL,
                "ExternalProvider" character varying(50) NULL,
                "ExternalPaymentId" character varying(100) NULL,
                CONSTRAINT "PK_receipt_payments" PRIMARY KEY ("Id"),
                CONSTRAINT "FK_receipt_payments_receipts_ReceiptId" FOREIGN KEY ("ReceiptId") REFERENCES receipts ("Id") ON DELETE CASCADE
            );
            """,
            cancellationToken);

        await _dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE INDEX IF NOT EXISTS "IX_receipt_payments_ReceiptId"
            ON receipt_payments ("ReceiptId");
            """,
            cancellationToken);
    }

    private static GiftCertificate CreateGiftCertificate(string code, decimal amount)
    {
        return new GiftCertificate
        {
            Code = code,
            InitialAmount = amount,
            Balance = amount,
            Status = "Active",
            CreatedAt = DateTime.UtcNow
        };
    }
}
