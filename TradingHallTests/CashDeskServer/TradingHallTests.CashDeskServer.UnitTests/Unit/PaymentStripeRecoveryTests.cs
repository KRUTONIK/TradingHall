using System.Net;
using System.Text.Json;
using CashDeskServer.Api.Clients;
using CashDeskServer.Api.Controllers;
using CashDeskServer.Api.Infrastructure.Persistence;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Services.Acquiring;
using CashDeskServer.Api.State;
using CashDeskServer.Api.Workstation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TradingHallTests.CashDeskServerTests.UnitTests.Fixtures;
using TradingHallTests.CashDeskServerTests.UnitTests.Helpers;
using Xunit;

namespace TradingHallTests.CashDeskServerTests.UnitTests.Unit;

public sealed class PaymentStripeRecoveryTests
{
    [Fact]
    public async Task CreateCardPayment_WhenStripeCreateFails_ShouldKeepReceiptReadyForOtherPayments()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var acquiring = new StripeRecoveryAcquiringService
        {
            CreateException = new InvalidOperationException("Не удалось создать платёж Stripe")
        };
        var controller = CreateController(storage, acquiringService: acquiring);

        var result = await controller.CreateCardPayment(
            receipt.LocalReceiptId,
            new CreateCardPaymentRequest(100m),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);

        var unchangedReceipt = await storage.GetReceiptAsync(receipt.LocalReceiptId, null, CancellationToken.None);
        Assert.NotNull(unchangedReceipt);
        Assert.Equal("ReadyForPayment", unchangedReceipt!.Status);
        Assert.Equal(0m, unchangedReceipt.PaidAmount);
        Assert.Empty(unchangedReceipt.Payments);
        Assert.Empty(await db.ExternalPayments.ToListAsync());
    }

    [Fact]
    public async Task Pay_WhenPendingStripeExists_ShouldAllowCashPayment()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var acquiring = new StripeRecoveryAcquiringService { StatusToReturn = "Pending" };
        var controller = CreateController(storage, acquiringService: acquiring);
        await CreateCardPaymentAsync(controller, receipt.LocalReceiptId, 100m);

        var result = await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 100m),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<PayReceiptResponse>(ok.Value);
        Assert.Equal("Paid", response.Receipt.Status);
        Assert.Equal("Cash", response.Receipt.PaymentType);
        Assert.Equal(100m, response.Receipt.PaidAmount);
    }

    [Fact]
    public async Task Pay_WhenPendingStripeExists_ShouldAllowGiftCertificatePayment()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var acquiring = new StripeRecoveryAcquiringService { StatusToReturn = "Pending" };
        var controller = CreateController(storage, request =>
        {
            if (request.RequestUri?.AbsolutePath == "/api/gift-certificates/validate")
            {
                return StubHttpMessageHandler.Json(
                    HttpStatusCode.OK,
                    "{\"code\":\"CERT-1000\",\"initialAmount\":1000,\"balance\":1000,\"status\":\"Active\",\"amount\":100,\"creditedAmount\":100,\"willBurnAmount\":900,\"isValid\":true,\"message\":\"Остаток сертификата сгорит после подтверждения чека\"}");
            }

            return CreateConfirmResponse();
        }, acquiring);
        await CreateCardPaymentAsync(controller, receipt.LocalReceiptId, 100m);

        var result = await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "GiftCertificate", 100m, "CERT-1000"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<PayReceiptResponse>(ok.Value);
        Assert.Equal("Paid", response.Receipt.Status);
        Assert.Equal("GiftCertificate", response.Receipt.PaymentType);
        Assert.Equal(100m, response.Receipt.PaidAmount);
    }

    [Fact]
    public async Task GetCardPaymentStatus_WhenStripeSucceedsAfterCashPayment_ShouldIgnoreDuplicateAndKeepPaidAmount()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var acquiring = new StripeRecoveryAcquiringService { StatusToReturn = "Pending" };
        var controller = CreateController(storage, acquiringService: acquiring);
        var created = await CreateCardPaymentAsync(controller, receipt.LocalReceiptId, 100m);

        await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 100m),
            CancellationToken.None);

        acquiring.StatusToReturn = "Succeeded";

        var firstStatusResult = await controller.GetCardPaymentStatus(created.PaymentId, CancellationToken.None);
        var firstOk = Assert.IsType<OkObjectResult>(firstStatusResult);
        var firstResponse = Assert.IsType<CardPaymentStatusResponse>(firstOk.Value);
        Assert.Equal("AlreadyPaid", firstResponse.Status);
        Assert.False(firstResponse.Paid);
        Assert.Equal(100m, firstResponse.Receipt!.PaidAmount);
        Assert.Single(firstResponse.Receipt.Payments);
        Assert.Equal("Cash", firstResponse.Receipt.PaymentType);

        var secondStatusResult = await controller.GetCardPaymentStatus(created.PaymentId, CancellationToken.None);
        var secondOk = Assert.IsType<OkObjectResult>(secondStatusResult);
        var secondResponse = Assert.IsType<CardPaymentStatusResponse>(secondOk.Value);
        Assert.Equal("AlreadyPaid", secondResponse.Status);
        Assert.False(secondResponse.Paid);
        Assert.Equal(100m, secondResponse.Receipt!.PaidAmount);
        Assert.Single(secondResponse.Receipt.Payments);

        var externalPayment = await storage.GetExternalPaymentAsync(created.PaymentId, CancellationToken.None);
        Assert.NotNull(externalPayment);
        Assert.Equal("Ignored", externalPayment!.Status);
        Assert.False(string.IsNullOrWhiteSpace(externalPayment.LastError));
    }

    private static CashController CreateController(
        ILocalCashDeskStorage storage,
        Func<HttpRequestMessage, HttpResponseMessage>? erpHandler = null,
        IStripeAcquiringService? acquiringService = null)
    {
        var session = new CashDeskSessionState();
        session.SetCashier("token-test", TestDataFactory.CashierLogin, TestDataFactory.CashierName);
        session.SetWorkstation(TestDataFactory.WorkstationCode);

        var erp = new ErpClient(new HttpClient(new StubHttpMessageHandler((request, _) =>
            Task.FromResult(erpHandler?.Invoke(request) ?? CreateConfirmResponse())))
        {
            BaseAddress = new Uri("http://localhost:8081")
        });

        return new CashController(
            erp,
            session,
            storage,
            new WorkstationCodeProvider(new ConfigurationBuilder().Build()),
            acquiringService ?? new StripeRecoveryAcquiringService());
    }

    private static async Task<LocalReceipt> CreateReadyReceiptAsync(ILocalCashDeskStorage storage)
    {
        var shift = await storage.OpenShiftAsync(
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);

        return await storage.SaveCalculatedReceiptAsync(
            TestDataFactory.CreateCalculateRequest(),
            TestDataFactory.CreateCalculateResult(),
            shift.ShiftId,
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);
    }

    private static async Task<CreateCardPaymentResponse> CreateCardPaymentAsync(
        CashController controller,
        string localReceiptId,
        decimal amount)
    {
        var createResult = await controller.CreateCardPayment(
            localReceiptId,
            new CreateCardPaymentRequest(amount),
            CancellationToken.None);
        var ok = Assert.IsType<OkObjectResult>(createResult);
        return Assert.IsType<CreateCardPaymentResponse>(ok.Value);
    }

    private static HttpResponseMessage CreateConfirmResponse()
    {
        return StubHttpMessageHandler.Json(
            HttpStatusCode.OK,
            JsonSerializer.Serialize(TestDataFactory.CreateConfirmedWorkflowResult()));
    }

    private sealed class StripeRecoveryAcquiringService : IStripeAcquiringService
    {
        private int _counter;

        public string StatusToReturn { get; set; } = "Succeeded";
        public Exception? CreateException { get; set; }

        public Task<StripeCheckoutPayment> CreateCheckoutSessionAsync(
            LocalReceipt receipt,
            decimal amount,
            CancellationToken cancellationToken)
        {
            if (CreateException is not null)
            {
                throw CreateException;
            }

            var sessionId = $"cs_test_{Interlocked.Increment(ref _counter)}";
            return Task.FromResult(new StripeCheckoutPayment(
                "Stripe",
                sessionId,
                null,
                "Pending",
                amount,
                "rub",
                $"https://checkout.stripe.test/pay/{sessionId}",
                DateTime.UtcNow));
        }

        public Task<StripeCheckoutPaymentStatus> GetCheckoutSessionStatusAsync(
            string providerSessionId,
            CancellationToken cancellationToken)
        {
            var message = StatusToReturn switch
            {
                "Canceled" => "Платёж Stripe отменён",
                "Expired" => "Платёж Stripe истёк",
                "Failed" => "Платёж Stripe не завершён",
                _ => null
            };

            return Task.FromResult(new StripeCheckoutPaymentStatus(
                "Stripe",
                providerSessionId,
                StatusToReturn == "Succeeded" ? "pi_test_123" : null,
                StatusToReturn,
                StatusToReturn == "Succeeded",
                StatusToReturn == "Succeeded" ? DateTime.UtcNow : null,
                message));
        }
    }
}
