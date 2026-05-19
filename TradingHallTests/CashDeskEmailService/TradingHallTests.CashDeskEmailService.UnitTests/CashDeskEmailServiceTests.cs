using CashDeskEmailService.Api.Models;
using CashDeskEmailService.Api.Services;
using CashDeskEmailService.Api.Storage;
using Xunit;

namespace TradingHallTests.CashDeskEmailServiceTests.UnitTests;

public sealed class CashDeskEmailServiceTests
{
    [Fact]
    public async Task ReceiptPdfBuilder_WhenReceiptProvided_ShouldReturnBytes()
    {
        var builder = new ReceiptPdfBuilder();

        var pdf = await builder.BuildReceiptPdfAsync(CreateReceiptModel(), CancellationToken.None);

        Assert.NotEmpty(pdf);
    }

    [Fact]
    public async Task InvoicePdfBuilder_WhenInvoiceProvided_ShouldReturnBytes()
    {
        var builder = new InvoicePdfBuilder();

        var pdf = await builder.BuildInvoicePdfAsync(CreateInvoiceModel(), CancellationToken.None);

        Assert.NotEmpty(pdf);
    }

    [Fact]
    public async Task SendReceipt_WhenRequestIsValid_ShouldAttachReceiptPdf()
    {
        var sender = new CapturingEmailSender();
        var service = CreateService(sender);

        var response = await service.SendReceiptAsync(
            new SendReceiptEmailRequest
            {
                CustomerEmail = "buyer@test.ru",
                DocumentType = EmailDocumentTypes.Receipt,
                Receipt = CreateReceiptModel()
            },
            CancellationToken.None);

        Assert.Equal("Sent", response.Status);
        Assert.StartsWith("receipt_", response.AttachmentName);
        Assert.Equal(EmailDocumentTypes.Receipt, response.DocumentType);
        Assert.NotNull(sender.LastMessage);
        var attachment = Assert.Single(sender.LastMessage!.Attachments);
        Assert.Equal("application/pdf", attachment.ContentType);
        Assert.StartsWith("receipt_", attachment.FileName);
        Assert.NotEmpty(attachment.ContentBytes);
    }

    [Fact]
    public async Task SendInvoice_WhenRequestIsValid_ShouldAttachInvoicePdf()
    {
        var sender = new CapturingEmailSender();
        var service = CreateService(sender);

        var response = await service.SendReceiptAsync(
            new SendReceiptEmailRequest
            {
                CustomerEmail = "buyer@test.ru",
                DocumentType = EmailDocumentTypes.Invoice,
                Invoice = CreateInvoiceModel()
            },
            CancellationToken.None);

        Assert.Equal("Sent", response.Status);
        Assert.StartsWith("invoice_", response.AttachmentName);
        Assert.Equal(EmailDocumentTypes.Invoice, response.DocumentType);
        Assert.NotNull(sender.LastMessage);
        var attachment = Assert.Single(sender.LastMessage!.Attachments);
        Assert.Equal("application/pdf", attachment.ContentType);
        Assert.StartsWith("invoice_", attachment.FileName);
        Assert.NotEmpty(attachment.ContentBytes);
    }

    [Fact]
    public async Task SendReceipt_WhenSenderFails_ShouldReturnFailed()
    {
        var sender = new CapturingEmailSender(new EmailSendResult(false, "Не удалось отправить документ"));
        var service = CreateService(sender);

        var response = await service.SendReceiptAsync(
            new SendReceiptEmailRequest
            {
                CustomerEmail = "buyer@test.ru",
                DocumentType = EmailDocumentTypes.Receipt,
                Receipt = CreateReceiptModel()
            },
            CancellationToken.None);

        Assert.Equal("Failed", response.Status);
        Assert.Equal("Не удалось отправить документ", response.ErrorMessage);
    }

    private static CashDeskEmailService.Api.Services.CashDeskEmailService CreateService(CapturingEmailSender sender)
    {
        return new CashDeskEmailService.Api.Services.CashDeskEmailService(
            sender,
            new InMemoryEmailReceiptStorage(),
            new ReceiptPdfBuilder(),
            new InvoicePdfBuilder());
    }

    private static ReceiptEmailModel CreateReceiptModel()
    {
        return new ReceiptEmailModel
        {
            LocalReceiptId = "local-1",
            ErpReceiptId = 1001,
            CreatedAt = new DateTime(2026, 5, 19, 12, 0, 0, DateTimeKind.Utc),
            CashierName = "Тестовый кассир",
            WorkstationCode = "WS-TEST-01",
            InitialAmount = 150m,
            DiscountAmount = 10m,
            TotalAmount = 140m,
            PaidAmount = 140m,
            Items =
            [
                new ReceiptEmailItem("Молоко", "4600000000010", 1, 2m, 70m, 140m)
            ],
            Payments =
            [
                new ReceiptEmailPayment("Cash", 140m, 200m, 60m, null, null, null)
            ]
        };
    }

    private static InvoiceEmailModel CreateInvoiceModel()
    {
        return new InvoiceEmailModel
        {
            LocalReceiptId = "local-1",
            InvoiceNumber = "INV-20260519-000001",
            ErpReceiptId = 1001,
            CreatedAt = new DateTime(2026, 5, 19, 12, 0, 0, DateTimeKind.Utc),
            CashierName = "Тестовый кассир",
            WorkstationCode = "WS-TEST-01",
            TotalAmount = 140m,
            Items =
            [
                new InvoiceEmailItem("Молоко", "4600000000010", 1, 2m, 70m, 140m)
            ]
        };
    }

    private sealed class CapturingEmailSender : IEmailSender
    {
        private readonly EmailSendResult _result;

        public CapturingEmailSender(EmailSendResult? result = null)
        {
            _result = result ?? new EmailSendResult(true);
        }

        public EmailMessage? LastMessage { get; private set; }

        public Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            LastMessage = message;
            return Task.FromResult(_result);
        }
    }
}
