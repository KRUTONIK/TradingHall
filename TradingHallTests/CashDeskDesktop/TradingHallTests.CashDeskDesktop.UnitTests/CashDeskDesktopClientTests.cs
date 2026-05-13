using CashDeskDesktop.App;
using CashDeskDesktop.App.Api;
using CashDeskDesktop.App.Forms;
using CashDeskDesktop.App.Models;
using System.Reflection;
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
    public void LoginForm_ShouldNotContainTestCredentialHint()
    {
        var source = ReadSource("CashDeskDesktop/CashDeskDesktop.App/Forms/LoginForm.cs");

        Assert.DoesNotContain("Тест: cashier / cashier123", source);
        Assert.DoesNotContain("manager / manager123", source);
    }

    [Fact]
    public void CalculationResultForm_ShouldNotRenderBonusRows()
    {
        var source = ReadSource("CashDeskDesktop/CashDeskDesktop.App/Forms/CalculationResultForm.cs");

        Assert.DoesNotContain("Бонусы списаны:", source);
        Assert.DoesNotContain("Бонусы начислятся:", source);
    }

    [Fact]
    public void MainForm_ShouldUseAutomaticPollingForLoyaltyStatuses()
    {
        var source = ReadSource("CashDeskDesktop/CashDeskDesktop.App/Forms/MainForm.cs");

        Assert.Contains("StartReceiptPolling(_currentReceipt.LocalReceiptId)", source);
        Assert.Contains("IsReceiptStillWaiting", source);
        Assert.Contains("StopReceiptPolling(\"чек готов к оплате\")", source);
        Assert.Contains("endpoint=/api/cash/receipts/{localReceiptId}", source);
    }

    [Theory]
    [InlineData("ReadyForPayment")]
    [InlineData("Calculated")]
    [InlineData("LoyaltyCalculated")]
    [InlineData("Ready")]
    public void MainForm_ShouldTreatReadyStatusesAsReadyForPayment(string status)
    {
        Assert.True(InvokeMainFormStatusHelper("IsReceiptReadyForPayment", status));
    }

    [Theory]
    [InlineData("WaitingForLoyalty")]
    [InlineData("SentToErp")]
    [InlineData("SyncPending")]
    [InlineData("Processing")]
    public void MainForm_ShouldKeepPollingForWaitingStatuses(string status)
    {
        Assert.True(InvokeMainFormStatusHelper("IsReceiptStillWaiting", status));
    }

    [Theory]
    [InlineData("Failed")]
    [InlineData("Error")]
    [InlineData("LoyaltyFailed")]
    public void MainForm_ShouldNotTreatFailedStatusesAsWaiting(string status)
    {
        Assert.False(InvokeMainFormStatusHelper("IsReceiptStillWaiting", status));
    }

    [Fact]
    public void MainForm_HistoryGrid_ShouldNotShowCustomerPhoneColumn()
    {
        var source = ReadSource("CashDeskDesktop/CashDeskDesktop.App/Forms/MainForm.cs");

        Assert.Contains("_historyGrid.AutoGenerateColumns = false", source);
        Assert.DoesNotContain("nameof(ReceiptHistoryItemDto.CustomerPhone)", source);
    }

    private static string ReadSource(string relativePath)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var path = Path.Combine(directory.FullName, relativePath);
            if (File.Exists(path))
            {
                return File.ReadAllText(path);
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException($"Не найден исходный файл {relativePath}");
    }

    private static bool InvokeMainFormStatusHelper(string methodName, string status)
    {
        var method = typeof(MainForm).GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        return Assert.IsType<bool>(method!.Invoke(null, [status]));
    }
}
