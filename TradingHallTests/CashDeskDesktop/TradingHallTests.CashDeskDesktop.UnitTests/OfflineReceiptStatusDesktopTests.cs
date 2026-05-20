using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using CashDeskDesktop.App.Api;
using CashDeskDesktop.App.Forms;
using CashDeskDesktop.App.Models;
using CashDeskDesktop.App.Services.Printing;
using Xunit;

namespace TradingHallTests.CashDeskDesktopTests.UnitTests;

public sealed class OfflineReceiptStatusDesktopTests
{
    [Fact]
    public void MainForm_TranslateReceiptStatus_WhenCompletedOffline_ShouldShowFriendlyText()
    {
        var method = typeof(MainForm).GetMethod("TranslateReceiptStatus", BindingFlags.Static | BindingFlags.NonPublic);

        var result = Assert.IsType<string>(method!.Invoke(null, new object?[] { "CompletedOffline" }));

        Assert.Equal("Продажа завершена локально", result);
    }

    [Fact]
    public void MainForm_TranslateSyncQueueStatus_WhenPending_ShouldShowFriendlyText()
    {
        var method = typeof(MainForm).GetMethod("TranslateSyncQueueStatus", BindingFlags.Static | BindingFlags.NonPublic);

        var result = Assert.IsType<string>(method!.Invoke(null, new object?[] { "Pending" }));

        Assert.Equal("Ожидает отправки", result);
    }

    [Fact]
    public void MainForm_TranslateSyncOperationType_WhenSubmitOfflineReceipt_ShouldShowFriendlyText()
    {
        var method = typeof(MainForm).GetMethod("TranslateSyncOperationType", BindingFlags.Static | BindingFlags.NonPublic);

        var result = Assert.IsType<string>(method!.Invoke(null, new object?[] { "SubmitOfflineReceipt" }));

        Assert.Equal("Отправка offline-чека в ERP", result);
    }

    [Fact]
    public void SaleCompletedForm_WhenOfflineReceipt_ShouldShowSeparateSaleAndSyncStatuses()
    {
        using var form = CreateSaleCompletedForm();

        var saleStatusLabel = GetField<Label>(form, "_saleStatusLabel");
        var syncStatusLabel = GetField<Label>(form, "_syncStatusLabel");

        Assert.Equal("Продажа завершена локально", saleStatusLabel.Text);
        Assert.Equal("Ожидает отправки в ERP", syncStatusLabel.Text);
    }

    [Fact]
    public void SaleCompletedForm_WhenOfflineReceipt_ShouldKeepPrintAndEmailButtonsEnabled()
    {
        using var form = CreateSaleCompletedForm();

        Assert.True(FindButton(form, "Печать чека").Enabled);
        Assert.True(FindButton(form, "Товарная накладная").Enabled);
        Assert.True(FindButton(form, "Отправить чек на email").Enabled);
        Assert.True(FindButton(form, "Новый чек").Enabled);
        Assert.False(FindButton(form, "Фискализировать").Enabled);
    }

    private static SaleCompletedForm CreateSaleCompletedForm()
    {
        var httpClient = new HttpClient(new TestHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { })
        }))
        {
            BaseAddress = new Uri("http://localhost")
        };

        return new SaleCompletedForm(
            new CashDeskApiClient(httpClient),
            new LocalReceiptDto
            {
                LocalReceiptId = "local-1",
                ShiftId = "shift-1",
                Status = "CompletedOffline",
                SyncStatus = "Pending",
                IsOfflineCreated = true,
                FinalAmount = 100m,
                PaidAmount = 100m,
                PaymentType = "Cash",
                WorkstationCode = "WS-TEST-01",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            },
            null,
            new TestReceiptPrinterService(),
            new PrinterSettingsOptions());
    }

    private static TControl GetField<TControl>(object target, string fieldName)
        where TControl : class
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        return Assert.IsType<TControl>(field!.GetValue(target));
    }

    private static Button FindButton(Control root, string text)
    {
        foreach (Control control in root.Controls)
        {
            if (control is Button button && string.Equals(button.Text, text, StringComparison.Ordinal))
            {
                return button;
            }

            var nested = FindButtonOrDefault(control, text);
            if (nested is not null)
            {
                return nested;
            }
        }

        throw new Xunit.Sdk.XunitException($"Button '{text}' not found.");
    }

    private static Button? FindButtonOrDefault(Control root, string text)
    {
        foreach (Control control in root.Controls)
        {
            if (control is Button button && string.Equals(button.Text, text, StringComparison.Ordinal))
            {
                return button;
            }

            var nested = FindButtonOrDefault(control, text);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private sealed class TestHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _send;

        public TestHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> send)
        {
            _send = send;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(_send(request));
        }
    }

    private sealed class TestReceiptPrinterService : IReceiptPrinterService
    {
        public IReadOnlyList<string> GetInstalledPrinters()
        {
            return ["Test Printer"];
        }

        public Task PrintReceiptAsync(ReceiptPrintModel receipt, string? printerName, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task PrintInvoiceAsync(InvoicePrintModel invoice, string? printerName, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task PrintTestPageAsync(string? printerName, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public Task CheckPrinterAsync(string? printerName, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
