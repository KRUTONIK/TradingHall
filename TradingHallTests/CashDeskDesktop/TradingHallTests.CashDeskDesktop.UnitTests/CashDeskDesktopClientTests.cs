using CashDeskDesktop.App;
using CashDeskDesktop.App.Api;
using CashDeskDesktop.App.Forms;
using CashDeskDesktop.App.Models;
using CashDeskDesktop.App.Services.Barcode;
using CashDeskDesktop.App.Services.Printing;
using CashDeskDesktop.App.Services.Scale;
using System.Reflection;
using System.Drawing.Printing;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace TradingHallTests.CashDeskDesktopTests.UnitTests;

public sealed class CashDeskDesktopClientTests
{
    [Fact]
    public void ClientConfig_ShouldHaveSafeDefaults()
    {
        var config = new ClientConfig();

        Assert.Equal("http://localhost:8083", config.CashDeskApi.BaseUrl);
        Assert.Equal("WS-TEST-01", config.Workstation.WorkstationCode);
        Assert.True(config.Scale.Enabled);
        Assert.Equal("http://localhost:8090", config.Scale.BaseUrl);
        Assert.Equal(5, config.Scale.TimeoutSeconds);
        Assert.True(config.BarcodeScanner.Enabled);
        Assert.Equal("http://localhost:8091", config.BarcodeScanner.BaseUrl);
        Assert.Equal(10, config.BarcodeScanner.TimeoutSeconds);
    }

    [Fact]
    public void ApiException_ShouldKeepDiagnosticContext()
    {
        var exception = new ApiException(
            "Ошибка API",
            statusCode: 502,
            details: "ERP недоступна",
            endpoint: "/api/cash/pay",
            responseBody: "{\"error\":\"bad gateway\"}");

        Assert.Equal(502, exception.StatusCode);
        Assert.Equal("ERP недоступна", exception.Details);
        Assert.Equal("/api/cash/pay", exception.Endpoint);
        Assert.Contains("bad gateway", exception.ResponseBody);
    }

    [Fact]
    public void LoginResponse_ShouldTreatManagerAndAdminAsAdministrators()
    {
        Assert.True(new LoginResponse { Role = "Manager" }.IsAdmin);
        Assert.True(new LoginResponse { Role = "Admin" }.IsAdmin);
        Assert.False(new LoginResponse { Role = "Cashier" }.IsAdmin);
    }

    [Fact]
    public void ReceiptItemDto_ShouldCalculateLineTotal()
    {
        var item = new ReceiptItemDto { ProductId = 1, Quantity = 2.5m, Price = 40m };

        Assert.Equal(100m, item.LineTotal);
    }

    [Fact]
    public void PaymentForm_WhenCashPaymentHasChange_ShouldShowLastCashChange()
    {
        var payments = new List<LocalReceiptPaymentDto>
        {
            new()
            {
                Id = 1,
                PaymentType = "Cash",
                Amount = 4065.98m,
                ReceivedAmount = 5000m,
                ChangeAmount = 934.02m,
                PaidAt = new DateTime(2026, 5, 17, 12, 0, 0, DateTimeKind.Utc)
            }
        };

        var changeAmount = PaymentForm.GetLastCashChangeAmountForDisplay(payments);

        Assert.Equal(934.02m, changeAmount);
    }

    [Fact]
    public void ReceiptPrintFormatter_WhenReceiptHasCashChange_ShouldIncludeChange()
    {
        var receipt = CreateReceiptForPrint();
        receipt.Payments.Add(new ReceiptPrintPaymentModel
        {
            PaymentType = "Cash",
            Amount = 4065.98m,
            ReceivedAmount = 5000m,
            ChangeAmount = 934.02m
        });

        var text = ReceiptPrintFormatter.FormatReceipt(receipt);

        Assert.Contains("Магазин / Торговый зал", text);
        Assert.Contains("Молоко", text);
        Assert.Contains("Итого", text);
        Assert.Contains("Сдача", text);
        Assert.Contains("934", text);
    }

    [Fact]
    public void ReceiptPrintFormatter_WhenPaymentIsGiftCertificate_ShouldIncludeCertificateCode()
    {
        var receipt = CreateReceiptForPrint();
        receipt.Payments.Add(new ReceiptPrintPaymentModel
        {
            PaymentType = "GiftCertificate",
            Amount = 700m,
            CertificateCode = "CERT-1000"
        });

        var text = ReceiptPrintFormatter.FormatReceipt(receipt);

        Assert.Contains("Сертификат", text);
        Assert.Contains("CERT-1000", text);
    }

    [Fact]
    public void ReceiptPrintFormatter_WhenReceiptHasNoItems_ShouldReturnReadableError()
    {
        var receipt = CreateReceiptForPrint();
        receipt.Items.Clear();

        var exception = Assert.Throws<InvalidOperationException>(() => ReceiptPrintFormatter.FormatReceipt(receipt));

        Assert.Equal("В чеке нет товаров для печати", exception.Message);
    }

    [Fact]
    public async Task TestReceiptPrinterService_WhenReceiptPrinted_ShouldStoreModel()
    {
        var printer = new TestReceiptPrinterService();
        var receipt = CreateReceiptForPrint();

        await printer.PrintReceiptAsync(receipt, "Тестовый принтер", CancellationToken.None);

        Assert.Same(receipt, printer.LastReceipt);
    }

    [Fact]
    public async Task WindowsReceiptPrinterService_WhenPrinterIsUnknown_ShouldReturnReadableError()
    {
        var printer = new WindowsReceiptPrinterService(new PrinterSettingsOptions());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            printer.CheckPrinterAsync("UNKNOWN_CASHDESK_PRINTER_FOR_TEST", CancellationToken.None));

        Assert.Equal("Выбранный принтер не найден. Выберите другой принтер в настройках.", exception.Message);
    }

    [Fact]
    public void WindowsReceiptPrinterService_WhenMicrosoftPrintToPdfSelected_ShouldReturnWarning()
    {
        var warning = WindowsReceiptPrinterService.GetPrinterWarning("Microsoft Print to PDF");

        Assert.Equal(
            "Выбран Microsoft Print to PDF. Чек будет сохранён в PDF, а не отправлен на физический принтер.",
            warning);
    }

    [Fact]
    public void WindowsReceiptPrinterService_WhenPrintFileNameIsNotNeeded_ShouldNotSetPrintFileName()
    {
        using var document = new PrintDocument();

        WindowsReceiptPrinterService.ConfigurePrinterSettingsForQueue(document, "Тестовый принтер");

        Assert.False(document.PrinterSettings.PrintToFile);
    }

    [Fact]
    public void ProductionPrinterService_ShouldUseWindowsImplementation()
    {
        IReceiptPrinterService printer = new WindowsReceiptPrinterService(new PrinterSettingsOptions());

        Assert.IsType<WindowsReceiptPrinterService>(printer);
    }

    [Fact]
    public async Task HttpScaleClient_WhenResponseIsValid_ShouldParseWeight()
    {
        var client = CreateScaleClient("""
            {
              "success": true,
              "weight": 1.245,
              "unit": "kg",
              "deviceName": "Python Scale Simulator",
              "createdAt": "2026-05-18T12:00:00Z"
            }
            """);

        var result = await client.GetWeightAsync();

        Assert.True(result.Success);
        Assert.Equal(1.245m, result.Weight);
        Assert.Equal("kg", result.Unit);
        Assert.Equal("Python Scale Simulator", result.DeviceName);
    }

    [Fact]
    public async Task HttpScaleClient_WhenScaleIsUnavailable_ShouldReturnReadableError()
    {
        var httpClient = new HttpClient(new TestHttpMessageHandler(_ => throw new HttpRequestException("connection refused")));
        var client = new HttpScaleClient(new ScaleOptions { BaseUrl = "http://scale.test" }, httpClient);

        var exception = await Assert.ThrowsAsync<ScaleClientException>(() => client.GetWeightAsync());

        Assert.Equal("Весы недоступны. Проверьте, что запущен scale_simulator.py", exception.Message);
    }

    [Fact]
    public async Task HttpScaleClient_WhenWeightIsZero_ShouldReturnReadableError()
    {
        var client = CreateScaleClient("""
            {
              "success": true,
              "weight": 0,
              "unit": "kg",
              "deviceName": "Python Scale Simulator",
              "createdAt": "2026-05-18T12:00:00Z"
            }
            """);

        var exception = await Assert.ThrowsAsync<ScaleClientException>(() => client.GetWeightAsync());

        Assert.Equal("Получен некорректный вес", exception.Message);
    }

    [Fact]
    public async Task HttpScaleClient_WhenStatusIsReady_ShouldReturnTrue()
    {
        var client = CreateScaleClient("""
            {
              "success": true,
              "status": "Ready",
              "deviceName": "Python Scale Simulator"
            }
            """);

        Assert.True(await client.CheckConnectionAsync());
    }

    [Fact]
    public async Task HttpBarcodeScannerClient_WhenResponseIsValid_ShouldParseBarcode()
    {
        var imagePath = CreateTempImageStub();
        try
        {
            var client = CreateBarcodeClient(request =>
            {
                Assert.Equal(HttpMethod.Post, request.Method);
                Assert.EndsWith("/api/barcode/recognize", request.RequestUri!.AbsolutePath);
                Assert.IsType<MultipartFormDataContent>(request.Content);

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""
                        {
                          "success": true,
                          "barcode": "100000000001",
                          "format": "CODE128",
                          "message": "Штрихкод распознан"
                        }
                        """)
                };
            });

            var result = await client.RecognizeFromImageAsync(imagePath);

            Assert.True(result.Success);
            Assert.Equal("100000000001", result.Barcode);
            Assert.Equal("CODE128", result.Format);
        }
        finally
        {
            File.Delete(imagePath);
        }
    }

    [Fact]
    public async Task HttpBarcodeScannerClient_WhenScannerReturnsFailure_ShouldReturnReadableError()
    {
        var imagePath = CreateTempImageStub();
        try
        {
            var client = CreateBarcodeClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {
                      "success": false,
                      "barcode": null,
                      "format": null,
                      "message": "Штрихкод не найден на изображении"
                    }
                    """)
            });

            var exception = await Assert.ThrowsAsync<BarcodeScannerException>(() =>
                client.RecognizeFromImageAsync(imagePath));

            Assert.Equal("Штрихкод не найден на изображении", exception.Message);
        }
        finally
        {
            File.Delete(imagePath);
        }
    }

    [Fact]
    public async Task HttpBarcodeScannerClient_WhenServiceUnavailable_ShouldReturnReadableError()
    {
        var imagePath = CreateTempImageStub();
        try
        {
            var httpClient = new HttpClient(new TestHttpMessageHandler(_ => throw new HttpRequestException("connection refused")));
            var client = new HttpBarcodeScannerClient(new BarcodeScannerOptions { BaseUrl = "http://barcode.test" }, httpClient);

            var exception = await Assert.ThrowsAsync<BarcodeScannerException>(() =>
                client.RecognizeFromImageAsync(imagePath));

            Assert.Equal("Сервис распознавания штрихкодов недоступен", exception.Message);
        }
        finally
        {
            File.Delete(imagePath);
        }
    }

    [Fact]
    public async Task HttpBarcodeScannerClient_WhenStatusIsReady_ShouldReturnTrue()
    {
        var client = CreateBarcodeClient(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""
                {
                  "success": true,
                  "status": "Ready",
                  "deviceName": "Python Barcode Scanner"
                }
                """)
        });

        Assert.True(await client.CheckConnectionAsync());
    }

    [Fact]
    public void MainForm_ShouldNotContainUpdateQuantityButton_AndReceiptGridShouldBeReadOnly()
    {
        using var form = new MainForm(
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

        Assert.DoesNotContain(FindControls<Button>(form), button => button.Text.Contains("Изменить", StringComparison.OrdinalIgnoreCase));

        var gridField = typeof(MainForm).GetField("_receiptItemsGrid", BindingFlags.Instance | BindingFlags.NonPublic);
        var grid = Assert.IsType<DataGridView>(gridField!.GetValue(form));
        Assert.True(grid.ReadOnly);
        Assert.Equal(DataGridViewEditMode.EditProgrammatically, grid.EditMode);
    }

    [Fact]
    public async Task ReceiptApiClient_SendEmailAsync_ShouldCallReceiptPdfEndpoint()
    {
        HttpRequestMessage? capturedRequest = null;
        using var httpClient = new HttpClient(new TestHttpMessageHandler(request =>
        {
            capturedRequest = request;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new SendEmailReceiptResponse
                {
                    Status = "Sent",
                    Message = "Документ отправлен на email",
                    AttachmentName = "receipt_local-1.pdf",
                    EmailResult = new SendReceiptEmailResponse
                    {
                        Status = "Sent",
                        CustomerEmail = "buyer@test.ru",
                        AttachmentName = "receipt_local-1.pdf",
                        DocumentType = "Receipt"
                    }
                })
            };
        }))
        {
            BaseAddress = new Uri("http://localhost")
        };
        using var api = new CashDeskApiClient(httpClient);

        var response = await api.Receipt.SendEmailAsync("local-1", "buyer@test.ru");

        Assert.Equal("Sent", response.Status);
        Assert.Equal("/api/receipts/local-1/send-email", capturedRequest!.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task ReceiptApiClient_SendInvoiceEmailAsync_ShouldCallInvoicePdfEndpoint()
    {
        HttpRequestMessage? capturedRequest = null;
        using var httpClient = new HttpClient(new TestHttpMessageHandler(request =>
        {
            capturedRequest = request;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new SendEmailReceiptResponse
                {
                    Status = "Sent",
                    Message = "Документ отправлен на email",
                    AttachmentName = "invoice_local-1.pdf",
                    EmailResult = new SendReceiptEmailResponse
                    {
                        Status = "Sent",
                        CustomerEmail = "buyer@test.ru",
                        AttachmentName = "invoice_local-1.pdf",
                        DocumentType = "Invoice"
                    }
                })
            };
        }))
        {
            BaseAddress = new Uri("http://localhost")
        };
        using var api = new CashDeskApiClient(httpClient);

        var response = await api.Receipt.SendInvoiceEmailAsync("local-1", "buyer@test.ru");

        Assert.Equal("Sent", response.Status);
        Assert.Equal("/api/receipts/local-1/send-invoice-email", capturedRequest!.RequestUri!.AbsolutePath);
    }

    private static ReceiptPrintModel CreateReceiptForPrint()
    {
        return new ReceiptPrintModel
        {
            LocalReceiptId = "local-1",
            ErpReceiptId = 10,
            CreatedAt = new DateTime(2026, 5, 17, 12, 0, 0, DateTimeKind.Utc),
            CashierName = "Кассир",
            WorkstationCode = "WS-TEST-01",
            InitialAmount = 4065.98m,
            DiscountAmount = 0m,
            FinalAmount = 4065.98m,
            Items =
            [
                new ReceiptPrintItemModel
                {
                    ProductId = 1,
                    ProductName = "Молоко",
                    Quantity = 2m,
                    Price = 95m,
                    LineTotal = 190m
                }
            ]
        };
    }

    private static HttpScaleClient CreateScaleClient(string json)
    {
        var httpClient = new HttpClient(new TestHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json)
            }));

        return new HttpScaleClient(new ScaleOptions { BaseUrl = "http://scale.test" }, httpClient);
    }

    private static HttpBarcodeScannerClient CreateBarcodeClient(Func<HttpRequestMessage, HttpResponseMessage> send)
    {
        var httpClient = new HttpClient(new TestHttpMessageHandler(send));
        return new HttpBarcodeScannerClient(
            new BarcodeScannerOptions { BaseUrl = "http://barcode.test", TimeoutSeconds = 10 },
            httpClient);
    }

    private static string CreateTempImageStub()
    {
        var path = Path.Combine(Path.GetTempPath(), $"barcode-test-{Guid.NewGuid():N}.png");
        File.WriteAllBytes(path, [1, 2, 3, 4]);
        return path;
    }

    private sealed class TestReceiptPrinterService : IReceiptPrinterService
    {
        public ReceiptPrintModel? LastReceipt { get; private set; }

        public IReadOnlyList<string> GetInstalledPrinters()
        {
            return ["Тестовый принтер"];
        }

        public Task PrintReceiptAsync(
            ReceiptPrintModel receipt,
            string? printerName,
            CancellationToken cancellationToken)
        {
            LastReceipt = receipt;
            return Task.CompletedTask;
        }

        public Task PrintInvoiceAsync(
            InvoicePrintModel invoice,
            string? printerName,
            CancellationToken cancellationToken)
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

    private sealed class TestHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _send;

        public TestHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> send)
        {
            _send = send;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(_send(request));
        }
    }

    private static IEnumerable<TControl> FindControls<TControl>(Control root)
        where TControl : Control
    {
        foreach (Control control in root.Controls)
        {
            if (control is TControl typed)
            {
                yield return typed;
            }

            foreach (var nested in FindControls<TControl>(control))
            {
                yield return nested;
            }
        }
    }
}
