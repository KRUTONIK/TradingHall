using System.Text.Json;
using TradingHallERP.Application.Common.Exceptions;
using TradingHallERP.Application.Models;
using TradingHallERP.Application.Services;
using TradingHallERP.Domain.Entities;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class SalesWorkflowEdgeTests
{
    [Fact]
    public async Task Calculate_should_throw_when_workstation_not_ready()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Products.Add(new Product { Id = 1, Name = "Молоко", CategoryId = 1, Price = 95m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var service = new SalesWorkflowService(db, new FakeErpMessagePublisher(), new ImmediateRequestCoordinator(new CalculateReceiptResult(1, "Calculated", 100m, 0m, 0m, 0m, null, null, Array.Empty<int>())));

        await Assert.ThrowsAsync<ConflictException>(() => service.CalculateAsync(
            new CalculateReceiptRequest("POS", "+7999", 100m, null, 0m, "WS-404", new[] { new SaleItemDto(1, 1m, 95m) }),
            UnitTestContexts.CreateCashierPrincipal(),
            CancellationToken.None));
    }

    [Fact]
    public async Task Calculate_should_throw_when_product_is_missing()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Workstations.Add(new Workstation { WorkstationCode = "WS-01", MachineName = "PC", CashdeskAttached = true, LoyaltyAttached = true, LastSeenAt = DateTime.UtcNow, State = "Ready" });
        await db.SaveChangesAsync();

        var service = new SalesWorkflowService(db, new FakeErpMessagePublisher(), new ImmediateRequestCoordinator(new CalculateReceiptResult(1, "Calculated", 100m, 0m, 0m, 0m, null, null, Array.Empty<int>())));

        await Assert.ThrowsAsync<ValidationExceptionEx>(() => service.CalculateAsync(
            new CalculateReceiptRequest("POS", "+7999", 100m, null, 0m, "WS-01", new[] { new SaleItemDto(777, 1m, 95m) }),
            UnitTestContexts.CreateCashierPrincipal(),
            CancellationToken.None));
    }

    [Fact]
    public async Task CashdeskSubmit_should_publish_pending_receipt_to_desktop_queue()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Workstations.Add(new Workstation { WorkstationCode = "WS-01", MachineName = "PC", CashdeskAttached = true, LoyaltyAttached = true, LastSeenAt = DateTime.UtcNow, State = "Ready" });
        db.Products.Add(new Product { Id = 1, Name = "Молоко", CategoryId = 7, Price = 100m, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeErpMessagePublisher();
        var service = new SalesWorkflowService(db, publisher, new ImmediateRequestCoordinator(new CalculateReceiptResult(1, "Calculated", 100m, 0m, 0m, 0m, null, null, Array.Empty<int>())));

        var result = await service.SubmitCashDeskReceiptAsync(
            new SubmitCashDeskReceiptRequest(
                "POS",
                100m,
                "WS-01",
                "corr-cashdesk",
                new[] { new SaleItemDto(1, 1m, 100m) },
                "local-1",
                "cashier",
                "Кассир",
                "shift-1"),
            UnitTestContexts.CreateCashierPrincipal(),
            CancellationToken.None);

        Assert.Equal("WaitingForLoyalty", result.Status);
        var message = Assert.Single(publisher.Messages);
        Assert.Equal("erp.desktop.receipts", message.Exchange);
        Assert.Equal("desktop.WS-01", message.RoutingKey);
        Assert.Equal("DesktopReceiptMessage", message.MessageType);
        Assert.DoesNotContain(publisher.Messages, x => x.MessageType == "CalculateLoyaltyCommand");
        Assert.Equal("WaitingForLoyalty", db.ReceiptWorkflowStates.Single().State);

        using var document = JsonDocument.Parse(message.PayloadJson);
        var root = document.RootElement;
        Assert.Equal("local-1", root.GetProperty("localReceiptId").GetString());
        Assert.Equal("corr-cashdesk", root.GetProperty("correlationId").GetString());
        Assert.Equal("WS-01", root.GetProperty("workstationCode").GetString());
        Assert.Equal(100m, root.GetProperty("initialAmount").GetDecimal());
        Assert.False(root.TryGetProperty("customerPhone", out _));
        Assert.Equal(7, root.GetProperty("items")[0].GetProperty("categoryId").GetInt32());
    }

    [Fact]
    public async Task Confirm_should_publish_command_and_update_workflow_state()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Receipts.Add(new Receipt { Id = 9, Status = "Calculated", DeviceCode = "POS", InitialAmount = 100m, FinalAmount = 80m, RequestedBonuses = 10m, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeErpMessagePublisher();
        var service = new SalesWorkflowService(db, publisher, new ImmediateRequestCoordinator(new WorkflowResult(9, "Confirmed", "ok")));

        var result = await service.ConfirmAsync(
            new ConfirmReceiptRequest(
                9,
                "WS-01",
                "cashdesk-corr",
                "local-1",
                "Mixed",
                80m,
                80m,
                DateTime.UtcNow,
                "cashier",
                "Кассир"),
            CancellationToken.None);

        Assert.Equal("Confirmed", result.Status);
        var message = Assert.Single(publisher.Messages);
        Assert.Equal("erp.loyalty.commands", message.Exchange);
        Assert.Equal("ConfirmReceiptCommand", message.MessageType);
        Assert.Equal("loyalty.commands", message.RoutingKey);
        Assert.Equal("cashdesk-corr", message.CorrelationId);
        using var document = JsonDocument.Parse(message.PayloadJson);
        Assert.Equal(9, document.RootElement.GetProperty("ReceiptId").GetInt32());
        Assert.Equal("WS-01", document.RootElement.GetProperty("WorkstationCode").GetString());
        Assert.Equal("ConfirmRequested", db.ReceiptWorkflowStates.Single().State);
    }

    [Fact]
    public async Task Rollback_should_publish_command_and_update_workflow_state()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Receipts.Add(new Receipt { Id = 10, Status = "Calculated", DeviceCode = "POS", InitialAmount = 100m, FinalAmount = 80m, RequestedBonuses = 10m, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        var publisher = new FakeErpMessagePublisher();
        var service = new SalesWorkflowService(db, publisher, new ImmediateRequestCoordinator(new WorkflowResult(10, "RolledBack", "cancel")));

        var result = await service.RollbackAsync(new RollbackReceiptRequest(10, "WS-01", "cancel"), CancellationToken.None);

        Assert.Equal("RolledBack", result.Status);
        Assert.Contains(publisher.Messages, x => x.MessageType == "RollbackReceiptCommand" && x.RoutingKey == "loyalty.commands");
        Assert.Equal("RollbackRequested", db.ReceiptWorkflowStates.Single().State);
    }

    [Fact]
    public async Task GetReceipt_should_return_flat_item_status_dto()
    {
        await using var db = UnitTestContexts.CreateErpDb();
        db.Receipts.Add(new Receipt
        {
            Id = 11,
            Status = "Calculated",
            DeviceCode = "POS-01",
            InitialAmount = 200m,
            FinalAmount = 150m,
            RequestedBonuses = 20m,
            CustomerPhoneSnapshot = "+79990004001",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Items = new List<ReceiptItem> { new() { ProductId = 1, Quantity = 2m, Price = 95m } }
        });
        await db.SaveChangesAsync();

        var service = new SalesWorkflowService(db, new FakeErpMessagePublisher(), new ImmediateRequestCoordinator(new WorkflowResult(11, "Confirmed", "ok")));
        var dto = await service.GetReceiptAsync(11, CancellationToken.None);

        Assert.NotNull(dto);
        Assert.Single(dto!.Items);
        Assert.Equal(1, dto.Items.Single().ProductId);
    }
}
