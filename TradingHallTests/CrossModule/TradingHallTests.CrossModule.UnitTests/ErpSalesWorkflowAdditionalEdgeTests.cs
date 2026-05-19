using System.Text.Json;
using TradingHallERP.Application.Abstractions;
using TradingHallERP.Application.Common.Exceptions;
using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using TradingHallERP.Domain.Entities;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class ErpSalesWorkflowAdditionalEdgeTests
{
    [Fact]
    public async Task Calculate_should_trim_custom_correlation_id_and_include_product_categories_in_command()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        await SeedReadyWorkstationAndProductsAsync(db);
        var publisher = new FakeErpMessagePublisher();
        var resultPayload = new CalculateReceiptResult(1, "Calculated", 700m, 50m, 20m, 250m, null, null, new[] { 7 });
        var service = new SalesWorkflowService(db, publisher, new ImmediateRequestCoordinator(resultPayload));

        await service.CalculateAsync(
            new CalculateReceiptRequest(
                "POS-01",
                "+79990001122",
                1000m,
                null,
                50m,
                "WS-01",
                new[] { new SaleItemDto(1, 2m, 200m), new SaleItemDto(2, 3m, 200m) },
                "  manual-corr  "),
            UnitTestContexts.CreateCashierPrincipal(42),
            CancellationToken.None);

        var message = Assert.Single(publisher.Messages);
        Assert.Equal("manual-corr", message.CorrelationId);
        Assert.Equal("CalculateLoyaltyCommand", message.MessageType);

        using var document = JsonDocument.Parse(message.PayloadJson);
        var root = document.RootElement;
        Assert.Equal(42, root.GetProperty("CashierId").GetInt32());
        Assert.Equal("WS-01", root.GetProperty("WorkstationCode").GetString());
        Assert.Equal(10, root.GetProperty("Items")[0].GetProperty("CategoryId").GetInt32());
        Assert.Equal(20, root.GetProperty("Items")[1].GetProperty("CategoryId").GetInt32());
    }

    [Fact]
    public async Task Calculate_should_generate_default_correlation_id_when_missing()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        await SeedReadyWorkstationAndProductsAsync(db);
        var publisher = new FakeErpMessagePublisher();
        var service = new SalesWorkflowService(
            db,
            publisher,
            new ImmediateRequestCoordinator(new CalculateReceiptResult(1, "Calculated", 1000m, 0m, 0m, 0m, null, null, Array.Empty<int>())));

        await service.CalculateAsync(
            new CalculateReceiptRequest(
                "POS-01",
                "+79990001122",
                1000m,
                null,
                0m,
                "WS-01",
                new[] { new SaleItemDto(1, 2m, 200m), new SaleItemDto(2, 3m, 200m) }),
            UnitTestContexts.CreateCashierPrincipal(),
            CancellationToken.None);

        var workflow = Assert.Single(db.ReceiptWorkflowStates);
        Assert.StartsWith("receipt-", workflow.CorrelationId);
        Assert.EndsWith("-calculate", workflow.CorrelationId);
        Assert.Equal(workflow.CorrelationId, publisher.Messages.Single().CorrelationId);
    }

    [Fact]
    public async Task Calculate_should_reject_missing_cashier_claim_after_creating_auditable_receipt()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        await SeedReadyWorkstationAndProductsAsync(db);
        var publisher = new FakeErpMessagePublisher();
        var service = new SalesWorkflowService(
            db,
            publisher,
            new ImmediateRequestCoordinator(new CalculateReceiptResult(1, "Calculated", 1000m, 0m, 0m, 0m, null, null, Array.Empty<int>())));

        var ex = await Assert.ThrowsAsync<UnauthorizedExceptionEx>(() => service.CalculateAsync(
            new CalculateReceiptRequest(
                "POS-01",
                "+79990001122",
                1000m,
                null,
                0m,
                "WS-01",
                new[] { new SaleItemDto(1, 2m, 200m), new SaleItemDto(2, 3m, 200m) }),
            UnitTestContexts.CreateAnonymousPrincipal(),
            CancellationToken.None));

        Assert.Equal("cashier_claim_missing", ex.Code);
        Assert.Empty(publisher.Messages);
        Assert.Single(db.Receipts);
    }

    [Fact]
    public async Task Calculate_should_reject_deleted_product_and_not_publish_command()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Workstations.Add(new Workstation { WorkstationCode = "WS-01", MachineName = "PC", CashdeskAttached = true, LoyaltyAttached = true, LastSeenAt = DateTime.UtcNow, State = "Ready" });
        db.Products.Add(new Product { Id = 1, Name = "Deleted", CategoryId = 10, Price = 100m, IsDeleted = true, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeErpMessagePublisher();
        var service = new SalesWorkflowService(db, publisher, new ImmediateRequestCoordinator(new CalculateReceiptResult(1, "Calculated", 100m, 0m, 0m, 0m, null, null, Array.Empty<int>())));

        await Assert.ThrowsAsync<ValidationExceptionEx>(() => service.CalculateAsync(
            new CalculateReceiptRequest("POS-01", "+79990001122", 100m, null, 0m, "WS-01", new[] { new SaleItemDto(1, 1m, 100m) }),
            UnitTestContexts.CreateCashierPrincipal(),
            CancellationToken.None));

        Assert.Empty(publisher.Messages);
    }

    [Fact]
    public async Task Calculate_should_mark_workflow_as_timeout_when_loyalty_does_not_answer()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        await SeedReadyWorkstationAndProductsAsync(db);
        var publisher = new FakeErpMessagePublisher();
        var service = new SalesWorkflowService(db, publisher, new TimeoutRequestCoordinator());

        var ex = await Assert.ThrowsAsync<IntegrationException>(() => service.CalculateAsync(
            new CalculateReceiptRequest(
                "POS-01",
                "+79990001122",
                1000m,
                null,
                0m,
                "WS-01",
                new[] { new SaleItemDto(1, 2m, 200m), new SaleItemDto(2, 3m, 200m) },
                "corr-timeout"),
            UnitTestContexts.CreateCashierPrincipal(),
            CancellationToken.None));

        Assert.Equal("loyalty_timeout", ex.Code);
        Assert.Equal(504, ex.StatusCode);
        Assert.Equal("LoyaltyTimeout", db.Receipts.Single().Status);
        var workflow = db.ReceiptWorkflowStates.Single();
        Assert.Equal("LoyaltyTimeout", workflow.State);
        Assert.Contains("15 секунд", workflow.LastError);
    }

    [Fact]
    public async Task Calculate_should_mark_workflow_as_publish_failed_when_publisher_throws()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        await SeedReadyWorkstationAndProductsAsync(db);
        var service = new SalesWorkflowService(db, new ThrowingErpPublisher(), new ImmediateRequestCoordinator(new CalculateReceiptResult(1, "Calculated", 1000m, 0m, 0m, 0m, null, null, Array.Empty<int>())));

        var ex = await Assert.ThrowsAsync<IntegrationException>(() => service.CalculateAsync(
            new CalculateReceiptRequest(
                "POS-01",
                "+79990001122",
                1000m,
                null,
                0m,
                "WS-01",
                new[] { new SaleItemDto(1, 2m, 200m), new SaleItemDto(2, 3m, 200m) },
                "corr-publish-fail"),
            UnitTestContexts.CreateCashierPrincipal(),
            CancellationToken.None));

        Assert.Equal("loyalty_publish_failed", ex.Code);
        Assert.Equal("PublishFailed", db.Receipts.Single().Status);
        Assert.Equal("PublishFailed", db.ReceiptWorkflowStates.Single().State);
        Assert.Contains("broker-down", db.ReceiptWorkflowStates.Single().LastError);
    }

    [Fact]
    public async Task Confirm_should_upsert_workflow_and_publish_command_with_generated_correlation_id()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Receipts.Add(new Receipt { Id = 77, Status = "Calculated", DeviceCode = "POS-01", InitialAmount = 500m, FinalAmount = 450m, RequestedBonuses = 0m, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeErpMessagePublisher();
        var service = new SalesWorkflowService(db, publisher, new ImmediateRequestCoordinator(new WorkflowResult(77, "Confirmed", "ok")));

        await service.ConfirmAsync(new ConfirmReceiptRequest(77, "WS-01"), CancellationToken.None);

        var workflow = db.ReceiptWorkflowStates.Single();
        Assert.Equal("ConfirmRequested", workflow.State);
        Assert.Equal("receipt-77-confirm", workflow.CorrelationId);
        var message = Assert.Single(publisher.Messages);
        Assert.Equal("ConfirmReceiptCommand", message.MessageType);
        Assert.Equal("receipt-77-confirm", message.CorrelationId);
    }

    [Fact]
    public async Task Confirm_should_mark_timeout_and_keep_last_error_for_existing_workflow()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Receipts.Add(new Receipt { Id = 88, Status = "Calculated", DeviceCode = "POS-01", InitialAmount = 500m, FinalAmount = 450m, RequestedBonuses = 0m, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
        db.ReceiptWorkflowStates.Add(new ReceiptWorkflowState { ReceiptId = 88, State = "Calculated", CorrelationId = "old", WorkstationCode = "WS-01", UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var service = new SalesWorkflowService(db, new FakeErpMessagePublisher(), new TimeoutRequestCoordinator());

        var ex = await Assert.ThrowsAsync<IntegrationException>(() => service.ConfirmAsync(new ConfirmReceiptRequest(88, "WS-01", "corr-confirm-timeout"), CancellationToken.None));

        Assert.Equal("loyalty_timeout", ex.Code);
        Assert.Equal("LoyaltyTimeout", db.Receipts.Single().Status);
        var workflow = db.ReceiptWorkflowStates.Single();
        Assert.Equal("LoyaltyTimeout", workflow.State);
        Assert.Equal("corr-confirm-timeout", workflow.CorrelationId);
        Assert.Contains("Подтверждение", workflow.LastError);
    }

    [Fact]
    public async Task Confirm_should_redeem_gift_certificate_only_after_successful_confirmation()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Receipts.Add(new Receipt { Id = 90, Status = "Calculated", DeviceCode = "POS-01", InitialAmount = 700m, FinalAmount = 700m, RequestedBonuses = 0m, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
        db.GiftCertificates.Add(new GiftCertificate { Code = "CERT-1000", InitialAmount = 1000m, Balance = 1000m, Status = "Active", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var service = new SalesWorkflowService(db, new FakeErpMessagePublisher(), new ImmediateRequestCoordinator(new WorkflowResult(90, "Confirmed", "ok")));

        await service.ConfirmAsync(
            new ConfirmReceiptRequest(
                90,
                "WS-01",
                Payments: new[]
                {
                    new ConfirmReceiptPaymentDto("GiftCertificate", 700m, DateTime.UtcNow, "CERT-1000")
                }),
            CancellationToken.None);

        var certificate = db.GiftCertificates.Single();
        Assert.Equal("Used", certificate.Status);
        Assert.Equal(0m, certificate.Balance);
        Assert.NotNull(certificate.UsedAt);
    }

    [Fact]
    public async Task Confirm_should_not_redeem_gift_certificate_when_confirmation_failed()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Receipts.Add(new Receipt { Id = 92, Status = "Calculated", DeviceCode = "POS-01", InitialAmount = 700m, FinalAmount = 700m, RequestedBonuses = 0m, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
        db.GiftCertificates.Add(new GiftCertificate { Code = "CERT-1000", InitialAmount = 1000m, Balance = 1000m, Status = "Active", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var service = new SalesWorkflowService(db, new FakeErpMessagePublisher(), new ImmediateRequestCoordinator(new WorkflowResult(92, "Rejected", "not confirmed")));

        await service.ConfirmAsync(
            new ConfirmReceiptRequest(
                92,
                "WS-01",
                Payments: new[]
                {
                    new ConfirmReceiptPaymentDto("GiftCertificate", 700m, DateTime.UtcNow, "CERT-1000")
                }),
            CancellationToken.None);

        var certificate = db.GiftCertificates.Single();
        Assert.Equal("Active", certificate.Status);
        Assert.Equal(1000m, certificate.Balance);
        Assert.Null(certificate.UsedAt);
    }

    [Fact]
    public async Task Rollback_should_publish_reason_and_trim_custom_correlation_id()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Receipts.Add(new Receipt { Id = 91, Status = "Calculated", DeviceCode = "POS-01", InitialAmount = 500m, FinalAmount = 450m, RequestedBonuses = 0m, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeErpMessagePublisher();
        var service = new SalesWorkflowService(db, publisher, new ImmediateRequestCoordinator(new WorkflowResult(91, "RolledBack", "cancelled")));

        await service.RollbackAsync(new RollbackReceiptRequest(91, "WS-01", "Покупатель отказался", " corr-rollback "), CancellationToken.None);

        var message = Assert.Single(publisher.Messages);
        Assert.Equal("RollbackReceiptCommand", message.MessageType);
        Assert.Equal("corr-rollback", message.CorrelationId);
        using var document = JsonDocument.Parse(message.PayloadJson);
        Assert.Equal("Покупатель отказался", document.RootElement.GetProperty("Reason").GetString());
        Assert.Equal("RollbackRequested", db.ReceiptWorkflowStates.Single().State);
    }

    [Fact]
    public async Task SubmitCashDeskReceipt_should_reject_amount_mismatch_before_publishing()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Workstations.Add(new Workstation { WorkstationCode = "WS-01", MachineName = "PC", CashdeskAttached = true, LoyaltyAttached = false, LastSeenAt = DateTime.UtcNow, State = "Partial" });
        db.Products.Add(new Product { Id = 1, Name = "Milk", CategoryId = 10, Price = 100m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeErpMessagePublisher();
        var service = new SalesWorkflowService(db, publisher, new ImmediateRequestCoordinator(new CalculateReceiptResult(1, "WaitingForLoyalty", 100m, 0m, 0m, 0m, null, null, Array.Empty<int>())));

        await Assert.ThrowsAsync<ValidationExceptionEx>(() => service.SubmitCashDeskReceiptAsync(
            new SubmitCashDeskReceiptRequest("POS-01", 101m, "WS-01", "corr", new[] { new SaleItemDto(1, 1m, 100m) }),
            UnitTestContexts.CreateCashierPrincipal(),
            CancellationToken.None));

        Assert.Empty(publisher.Messages);
        Assert.Empty(db.Receipts);
    }

    [Fact]
    public async Task SubmitCashDeskReceipt_should_create_waiting_receipt_even_when_loyalty_side_not_attached_yet()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Workstations.Add(new Workstation { WorkstationCode = "WS-01", MachineName = "PC", CashdeskAttached = true, LoyaltyAttached = false, LastSeenAt = DateTime.UtcNow, State = "Partial" });
        db.Products.Add(new Product { Id = 1, Name = "Milk", CategoryId = 10, Price = 100m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeErpMessagePublisher();
        var service = new SalesWorkflowService(db, publisher, new ImmediateRequestCoordinator(new CalculateReceiptResult(1, "WaitingForLoyalty", 100m, 0m, 0m, 0m, null, null, Array.Empty<int>())));

        var result = await service.SubmitCashDeskReceiptAsync(
            new SubmitCashDeskReceiptRequest("POS-01", 100m, "WS-01", null, new[] { new SaleItemDto(1, 1m, 100m) }, "local-42", "cashier", "Иван", "shift-1"),
            UnitTestContexts.CreateCashierPrincipal(),
            CancellationToken.None);

        Assert.Equal("WaitingForLoyalty", result.Status);
        Assert.Equal("WaitingForLoyalty", db.ReceiptWorkflowStates.Single().State);
        var message = Assert.Single(publisher.Messages);
        Assert.Equal("DesktopReceiptMessage", message.MessageType);
        Assert.Equal("desktop.WS-01", message.RoutingKey);
        using var document = JsonDocument.Parse(message.PayloadJson);
        Assert.Equal("local-42", document.RootElement.GetProperty("localReceiptId").GetString());
        Assert.Equal("Milk", document.RootElement.GetProperty("items")[0].GetProperty("productName").GetString());
        Assert.Equal(10, document.RootElement.GetProperty("items")[0].GetProperty("categoryId").GetInt32());
    }

    private static async Task SeedReadyWorkstationAndProductsAsync(TradingHallERP.Infrastructure.Persistence.ErpDbContext db)
    {
        db.Workstations.Add(new Workstation { WorkstationCode = "WS-01", MachineName = "PC", CashdeskAttached = true, LoyaltyAttached = true, LastSeenAt = DateTime.UtcNow, State = "Ready" });
        db.Products.AddRange(
            new Product { Id = 1, Name = "Milk", CategoryId = 10, Price = 200m, CreatedAt = DateTime.UtcNow },
            new Product { Id = 2, Name = "Cheese", CategoryId = 20, Price = 200m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
    }

    private sealed class ThrowingErpPublisher : IMessagePublisher
    {
        public Task PublishAsync(string exchange, string routingKey, string messageType, string correlationId, string workstationCode, string payloadJson, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("broker-down");
    }
}
