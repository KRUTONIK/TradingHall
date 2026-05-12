using System.Net;
using System.Net.Http.Json;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Fiscal;
using CashDeskServer.Api.Models.Invoices;
using CashDeskServer.Api.Models.Shifts;
using CashDeskServer.Api.Models.Workstation;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Helpers;

internal static class CashDeskTestHelper
{
    public static Task<CashDeskServer.Api.Models.Auth.CashierLoginResponse> LoginCashierAsync(HttpClient client, string? workstationCode = null)
    {
        return AuthTestHelper.LoginCashierAsync(client, workstationCode);
    }

    public static Task<CashDeskServer.Api.Models.Auth.CashierLoginResponse> LoginManagerAsync(HttpClient client, string? workstationCode = null)
    {
        return AuthTestHelper.LoginManagerAsync(client, workstationCode);
    }

    public static async Task<EnsureWorkstationResponse> EnsureWorkstationAsync(HttpClient client, string? workstationCode = null)
    {
        var code = string.IsNullOrWhiteSpace(workstationCode)
            ? TestDataFactory.WorkstationCode
            : workstationCode.Trim();

        AuthTestHelper.EnsureWorkstationHeaders(client, code);

        var response = await client.PostAsJsonAsync(
            "/api/workstation/ensure",
            new EnsureWorkstationRequest(code, "TEST-PC"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<EnsureWorkstationResponse>(response);
    }

    public static async Task<CashShift> OpenShiftAsync(HttpClient client)
    {
        var response = await client.PostAsync("/api/shifts/open", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<CashShift>(response);
    }

    public static async Task<CreateDraftReceiptResponse> CreateDraftAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            "/api/cash/receipts/draft",
            TestDataFactory.CreateDraftReceiptRequest());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<CreateDraftReceiptResponse>(response);
    }

    public static async Task<LocalReceipt> AddItemAsync(
        HttpClient client,
        string localReceiptId,
        int productId = 1,
        decimal quantity = 1m)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/cash/receipts/{localReceiptId}/items",
            TestDataFactory.CreateAddItemRequest(productId, quantity));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<LocalReceipt>(response);
    }

    public static async Task<LocalReceipt> AddItemByBarcodeAsync(
        HttpClient client,
        string localReceiptId,
        string barcode = "4600000000010",
        decimal quantity = 1m)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/cash/receipts/{localReceiptId}/items/by-barcode",
            TestDataFactory.CreateAddItemByBarcodeRequest(barcode, quantity));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<LocalReceipt>(response);
    }

    public static async Task<LocalReceipt> UpdateItemAsync(
        HttpClient client,
        string localReceiptId,
        int productId,
        decimal quantity)
    {
        var response = await client.PutAsJsonAsync(
            $"/api/cash/receipts/{localReceiptId}/items/{productId}",
            TestDataFactory.CreateUpdateItemQuantityRequest(quantity));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<LocalReceipt>(response);
    }

    public static async Task<LocalReceipt> DeleteItemAsync(
        HttpClient client,
        string localReceiptId,
        int productId)
    {
        var response = await client.DeleteAsync($"/api/cash/receipts/{localReceiptId}/items/{productId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<LocalReceipt>(response);
    }

    public static async Task<CalculateReceiptResponse> CalculateDraftAsync(
        HttpClient client,
        string localReceiptId)
    {
        var response = await client.PostAsync($"/api/cash/receipts/{localReceiptId}/calculate", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var submit = await AssertHelper.ReadJsonAsync<SendReceiptToErpResponse>(response);
        var receiptResponse = await client.GetAsync($"/api/cash/receipts/{localReceiptId}");
        Assert.Equal(HttpStatusCode.OK, receiptResponse.StatusCode);
        var receipt = await AssertHelper.ReadJsonAsync<LocalReceipt>(receiptResponse);
        return new CalculateReceiptResponse(
            receipt,
            new CalculateReceiptResult(
                submit.ErpReceiptId,
                submit.Status,
                receipt.FinalAmount,
                0m,
                0m,
                Math.Max(0m, receipt.InitialAmount - receipt.FinalAmount),
                new TerminalInfoDto(null, null, 0m, submit.Message),
                null,
                Array.Empty<int>()));
    }

    public static async Task<CalculateReceiptResponse> CalculateReceiptAsync(
        HttpClient client,
        CashCalculateRequest? request = null)
    {
        var response = await client.PostAsJsonAsync(
            "/api/cash/calculate",
            request ?? TestDataFactory.CreateCalculateRequest());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<CalculateReceiptResponse>(response);
    }

    public static async Task<PayReceiptResponse> PayReceiptAsync(
        HttpClient client,
        string localReceiptId,
        string paymentType = "Cash",
        decimal amount = 100m)
    {
        var response = await client.PostAsJsonAsync(
            "/api/cash/pay",
            TestDataFactory.CreatePayRequest(localReceiptId, paymentType, amount));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<PayReceiptResponse>(response);
    }

    public static Task<PayReceiptResponse> PayAsync(
        HttpClient client,
        string localReceiptId,
        string paymentType = "Cash",
        decimal amount = 100m)
    {
        return PayReceiptAsync(client, localReceiptId, paymentType, amount);
    }

    public static async Task<ConfirmReceiptResponse> ConfirmPaidAsync(HttpClient client, string localReceiptId)
    {
        var response = await client.PostAsJsonAsync(
            "/api/cash/confirm-paid",
            TestDataFactory.CreateConfirmPaidRequest(localReceiptId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<ConfirmReceiptResponse>(response);
    }

    public static async Task<FiscalizeReceiptResponse> FiscalizeAsync(HttpClient client, string localReceiptId)
    {
        var response = await client.PostAsync($"/api/fiscal/receipts/{localReceiptId}/fiscalize", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<FiscalizeReceiptResponse>(response);
    }

    public static async Task<PrintReceiptResponse> PrintAsync(HttpClient client, string localReceiptId)
    {
        var response = await client.GetAsync($"/api/fiscal/receipts/{localReceiptId}/print");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<PrintReceiptResponse>(response);
    }

    public static async Task<CreateInvoiceResponse> CreateInvoiceAsync(HttpClient client, string localReceiptId)
    {
        var response = await client.PostAsync($"/api/invoices/from-receipt/{localReceiptId}", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<CreateInvoiceResponse>(response);
    }

    public static async Task<InvoicePrintResponse> PrintInvoiceAsync(HttpClient client, string invoiceNumber)
    {
        var response = await client.GetAsync($"/api/invoices/{invoiceNumber}/print");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<InvoicePrintResponse>(response);
    }

    public static async Task<InvoiceDto> GetInvoiceAsync(HttpClient client, string invoiceNumber)
    {
        var response = await client.GetAsync($"/api/invoices/{invoiceNumber}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<InvoiceDto>(response);
    }

    public static async Task<InvoiceDto> GetInvoiceByReceiptAsync(HttpClient client, string localReceiptId)
    {
        var response = await client.GetAsync($"/api/invoices/by-receipt/{localReceiptId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<InvoiceDto>(response);
    }

    public static async Task<IReadOnlyCollection<InvoiceDto>> GetCurrentShiftInvoicesAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/invoices/current-shift");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<IReadOnlyCollection<InvoiceDto>>(response);
    }

    public static async Task<CloseShiftResult> CloseShiftAsync(HttpClient client)
    {
        var response = await client.PostAsync("/api/shifts/close", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await AssertHelper.ReadJsonAsync<CloseShiftResult>(response);
    }

    public static async Task LoginEnsureAndOpenShiftAsync(HttpClient client)
    {
        await AuthTestHelper.LoginCashierAsync(client);
        await EnsureWorkstationAsync(client);
        await OpenShiftAsync(client);
    }
}
