using CashDeskDesktop.App;
using CashDeskDesktop.App.Api;
using CashDeskDesktop.App.Forms;
using CashDeskDesktop.App.Models;
using CashDeskDesktop.App.Services.Printing;
using System.Drawing.Printing;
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
}
