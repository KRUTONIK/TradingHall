using System.Net;
using System.Net.Http.Json;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.EmailReceipts;
using Microsoft.EntityFrameworkCore;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Integration;

public sealed class EmailReceiptScenarioTests
{
    [Fact]
    public async Task SendEmailReceipt_WhenReceiptConfirmed_ShouldSendPdfRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        var receiptId = await CreateConfirmedReceiptAsync(client);

        var response = await client.PostAsJsonAsync(
            $"/api/receipts/{receiptId}/send-email",
            new SendEmailReceiptRequest { CustomerEmail = "buyer@test.ru" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<SendEmailReceiptResponse>();
        Assert.Equal("Sent", result!.Status);
        Assert.Equal("buyer@test.ru", result.EmailResult.CustomerEmail);
        Assert.StartsWith("receipt_", result.AttachmentName);
        Assert.NotNull(factory.LastEmailRequest);
        Assert.Equal(EmailDocumentTypes.Receipt, factory.LastEmailRequest!.DocumentType);
        Assert.NotNull(factory.LastEmailRequest.Receipt);
        Assert.NotEmpty(factory.LastEmailRequest.Receipt!.Items);
    }

    [Fact]
    public async Task SendInvoiceEmail_WhenReceiptConfirmed_ShouldSendPdfRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        var receiptId = await CreateConfirmedReceiptAsync(client);

        var response = await client.PostAsJsonAsync(
            $"/api/receipts/{receiptId}/send-invoice-email",
            new SendEmailReceiptRequest { CustomerEmail = "buyer@test.ru" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<SendEmailReceiptResponse>();
        Assert.Equal("Sent", result!.Status);
        Assert.StartsWith("invoice_", result.AttachmentName);
        Assert.NotNull(factory.LastEmailRequest);
        Assert.Equal(EmailDocumentTypes.Invoice, factory.LastEmailRequest!.DocumentType);
        Assert.NotNull(factory.LastEmailRequest.Invoice);
        Assert.NotEmpty(factory.LastEmailRequest.Invoice!.Items);
    }

    [Fact]
    public async Task SendEmailReceipt_WhenReceiptNotFound_ShouldReturnNotFound()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);

        var response = await client.PostAsJsonAsync(
            "/api/receipts/missing/send-email",
            new SendEmailReceiptRequest { CustomerEmail = "buyer@test.ru" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SendEmailReceipt_WhenReceiptDraft_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        var draft = await CashDeskTestHelper.CreateDraftAsync(client);

        var response = await client.PostAsJsonAsync(
            $"/api/receipts/{draft.LocalReceiptId}/send-email",
            new SendEmailReceiptRequest { CustomerEmail = "buyer@test.ru" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Чек ещё не оплачен", body);
    }

    [Fact]
    public async Task SendEmailReceipt_WhenEmailInvalid_ShouldReturnBadRequest()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        var receiptId = await CreateConfirmedReceiptAsync(client);

        var response = await client.PostAsJsonAsync(
            $"/api/receipts/{receiptId}/send-email",
            new SendEmailReceiptRequest { CustomerEmail = "bad-email" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Некорректный email", body);
    }

    [Fact]
    public async Task SendEmailReceipt_WhenSuccess_ShouldSaveLogWithAttachmentMetadata()
    {
        using var factory = new CashDeskTestFactory();
        using var client = factory.CreateClient();
        var receiptId = await CreateConfirmedReceiptAsync(client);

        var response = await client.PostAsJsonAsync(
            $"/api/receipts/{receiptId}/send-email",
            new SendEmailReceiptRequest { CustomerEmail = "buyer@test.ru" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var options = new DbContextOptionsBuilder<CashDeskLocalDbContext>()
            .UseSqlite($"Data Source={factory.DbPath}")
            .Options;
        await using var db = new CashDeskLocalDbContext(options);
        var log = await db.LocalEmailReceiptLogs.SingleAsync(x => x.LocalReceiptId == receiptId);
        Assert.Equal("Sent", log.Status);
        Assert.Equal("Receipt", log.DocumentType);
        Assert.StartsWith("receipt_", log.AttachmentFileName);
    }

    [Fact]
    public async Task SendInvoiceEmail_WhenEmailServiceUnavailable_ShouldSaveFailedLog()
    {
        using var factory = new CashDeskTestFactory { EmailServiceUnavailable = true };
        using var client = factory.CreateClient();
        var receiptId = await CreateConfirmedReceiptAsync(client);

        var response = await client.PostAsJsonAsync(
            $"/api/receipts/{receiptId}/send-invoice-email",
            new SendEmailReceiptRequest { CustomerEmail = "buyer@test.ru" });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var options = new DbContextOptionsBuilder<CashDeskLocalDbContext>()
            .UseSqlite($"Data Source={factory.DbPath}")
            .Options;
        await using var db = new CashDeskLocalDbContext(options);
        var log = await db.LocalEmailReceiptLogs.SingleAsync(x => x.LocalReceiptId == receiptId);
        Assert.Equal("Failed", log.Status);
        Assert.Equal("Invoice", log.DocumentType);
        Assert.StartsWith("invoice_", log.AttachmentFileName);
        Assert.Equal("buyer@test.ru", log.CustomerEmail);
    }

    private static async Task<string> CreateConfirmedReceiptAsync(HttpClient client)
    {
        await CashDeskTestHelper.LoginEnsureAndOpenShiftAsync(client);
        var draft = await CashDeskTestHelper.CreateDraftAsync(client);
        await CashDeskTestHelper.AddItemAsync(client, draft.LocalReceiptId, productId: 1, quantity: 1m);
        var calculation = await CashDeskTestHelper.CalculateDraftAsync(client, draft.LocalReceiptId);
        await CashDeskTestHelper.PayAsync(client, draft.LocalReceiptId, amount: calculation.Receipt.FinalAmount);
        await CashDeskTestHelper.ConfirmPaidAsync(client, draft.LocalReceiptId);
        return draft.LocalReceiptId;
    }
}
