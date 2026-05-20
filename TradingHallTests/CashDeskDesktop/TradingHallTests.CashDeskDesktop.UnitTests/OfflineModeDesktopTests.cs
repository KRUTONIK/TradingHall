using System.Drawing;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using CashDeskDesktop.App;
using CashDeskDesktop.App.Api;
using CashDeskDesktop.App.Forms;
using CashDeskDesktop.App.Models;
using CashDeskDesktop.App.Services.Barcode;
using CashDeskDesktop.App.Services.Printing;
using CashDeskDesktop.App.Services.Scale;
using Xunit;

namespace TradingHallTests.CashDeskDesktopTests.UnitTests;

public sealed class OfflineModeDesktopTests
{
    [Fact]
    public async Task ReceiptApiClient_GetCashDeskStatusAsync_ShouldCallCashStatusEndpoint()
    {
        HttpRequestMessage? capturedRequest = null;
        using var httpClient = new HttpClient(new TestHttpMessageHandler(request =>
        {
            capturedRequest = request;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new CashDeskStatusDto
                {
                    Mode = "Offline",
                    ErpAvailable = false,
                    CachedProductsCount = 12
                })
            };
        }))
        {
            BaseAddress = new Uri("http://localhost")
        };
        using var api = new CashDeskApiClient(httpClient);

        var result = await api.Receipt.GetCashDeskStatusAsync();

        Assert.Equal("Offline", result.Mode);
        Assert.False(result.ErpAvailable);
        Assert.Equal("/api/cash/status", capturedRequest!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public void MainForm_WhenOfflineModeUpdated_ShouldShowOfflineStatus()
    {
        using var form = CreateMainForm();

        InvokeNonPublicInstanceMethod(
            form,
            "UpdateCashDeskModeView",
            new CashDeskStatusDto
            {
                Mode = "Offline",
                ErpAvailable = false,
                CachedProductsCount = 42
            });

        var modeLabel = GetField<Label>(form, "_modeLabel");

        Assert.Equal("Режим: Offline", modeLabel.Text);
        Assert.Equal(Color.DarkOrange, modeLabel.ForeColor);
    }

    [Fact]
    public void MainForm_BuildCalculationResult_WhenReceiptOffline_ShouldUseOfflineMessage()
    {
        var method = typeof(MainForm).GetMethod("BuildCalculationResult", BindingFlags.Static | BindingFlags.NonPublic);

        var result = Assert.IsType<CalculateReceiptResult>(method!.Invoke(null, new object?[]
        {
            new LocalReceiptDto
            {
                LocalReceiptId = "local-1",
                Status = "ReadyForPayment",
                InitialAmount = 100m,
                FinalAmount = 100m,
                IsOfflineCreated = true
            }
        }));

        Assert.NotNull(result.TerminalInfo);
        Assert.Contains("лояльности", result.TerminalInfo!.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("синхронизирован", result.TerminalInfo.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static MainForm CreateMainForm()
    {
        return new MainForm(
            new CashDeskApiClient(new HttpClient(new TestHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { })
            }))
            {
                BaseAddress = new Uri("http://localhost")
            }),
            new LoginResponse { Role = "Cashier", DisplayName = "Тестовый кассир" },
            new ClientConfig(),
            new FakeScaleClient(),
            new FakeBarcodeScannerClient(),
            new TestReceiptPrinterService(),
            new PrinterSettingsStore(),
            new PrinterSettingsOptions());
    }

    private static TControl GetField<TControl>(object target, string fieldName)
        where TControl : class
    {
        var field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        return Assert.IsType<TControl>(field!.GetValue(target));
    }

    private static void InvokeNonPublicInstanceMethod(object target, string methodName, params object[] args)
    {
        var method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method!.Invoke(target, args);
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

    private sealed class FakeScaleClient : IScaleClient
    {
        public Task<ScaleWeightResult> GetWeightAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new ScaleWeightResult { Success = true, Weight = 1m, Unit = "kg", DeviceName = "Scale" });
        }

        public Task<bool> CheckConnectionAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(true);
        }
    }

    private sealed class FakeBarcodeScannerClient : IBarcodeScannerClient
    {
        public Task<BarcodeRecognizeResult> RecognizeFromImageAsync(string imagePath, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new BarcodeRecognizeResult { Success = true, Barcode = "4600000000010", Format = "CODE128" });
        }

        public Task<bool> CheckConnectionAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(true);
        }
    }
}
