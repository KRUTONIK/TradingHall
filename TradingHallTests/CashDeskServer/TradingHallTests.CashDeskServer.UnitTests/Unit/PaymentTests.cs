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

public sealed class PaymentTests
{
    [Fact]
    public async Task Pay_WhenReceiptReadyForPayment_ShouldSetPaid()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage, acquiringService: new TestAcquiringService());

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
    public async Task Pay_WhenCashPaymentTypeSupported_ShouldReturnSuccess()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage, acquiringService: new TestAcquiringService());

        var result = await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 100m),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<PayReceiptResponse>(ok.Value);
        Assert.Equal("Cash", response.Receipt.PaymentType);
        Assert.Contains("успешно", response.Message);
    }

    [Fact]
    public async Task Pay_WhenCardUsedThroughOldEndpoint_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage, acquiringService: new TestAcquiringService());

        var result = await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Card", 100m),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Для оплаты картой создайте платёж через эквайринг", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task Pay_WhenReceiptDoesNotExist_ShouldReturnNotFound()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        await OpenShiftAsync(storage);
        var controller = CreateController(storage, acquiringService: new TestAcquiringService());

        var result = await controller.Pay(
            TestDataFactory.CreatePayRequest("missing", "Cash", 100m),
            CancellationToken.None);

        Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal("Чек не найден", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task Pay_WhenReceiptNotReady_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        await storage.MarkReceiptRolledBackAsync(receipt.LocalReceiptId, CancellationToken.None);
        var controller = CreateController(storage);

        var result = await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 100m),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Чек ещё не готов к оплате", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task Pay_WhenFirstPaymentLessThanTotal_ShouldMakeReceiptPartiallyPaid()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage);

        var result = await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 40m),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<PayReceiptResponse>(ok.Value);
        Assert.Equal("PartiallyPaid", response.Receipt.Status);
        Assert.Equal("Cash", response.Receipt.PaymentType);
        Assert.Equal(40m, response.Receipt.PaidAmount);
        Assert.Single(response.Receipt.Payments);
    }

    [Fact]
    public async Task Pay_WhenSeveralPaymentsCoverTotal_ShouldMakeReceiptPaid()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage, acquiringService: new TestAcquiringService());

        await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 40m),
            CancellationToken.None);
        var response = await PayByCardThroughAcquiringAsync(controller, receipt.LocalReceiptId, 60m);

        Assert.Equal("Paid", response.Receipt!.Status);
        Assert.Equal("Mixed", response.Receipt.PaymentType);
        Assert.Equal(100m, response.Receipt.PaidAmount);
        Assert.Equal(2, response.Receipt.Payments.Count);
    }

    [Fact]
    public async Task CreateCardPayment_WhenPaymentAmountMoreThanRemaining_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage, acquiringService: new TestAcquiringService());
        await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 40m),
            CancellationToken.None);

        var result = await controller.CreateCardPayment(
            receipt.LocalReceiptId,
            new CreateCardPaymentRequest(70m),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Картой нельзя оплатить больше остатка по чеку", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task Pay_WhenCashAmountMoreThanRemaining_ShouldCreditOnlyRemainingAndReturnChange()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage, acquiringService: new TestAcquiringService());

        var result = await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 150m),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<PayReceiptResponse>(ok.Value);
        Assert.Equal("Paid", response.Receipt.Status);
        Assert.Equal(100m, response.CreditedAmount);
        Assert.Equal(150m, response.ReceivedAmount);
        Assert.Equal(50m, response.ChangeAmount);
        Assert.Equal(0m, response.RemainingAmountAfterPayment);
        Assert.Equal(100m, response.Receipt.PaidAmount);

        var payment = Assert.Single(response.Receipt.Payments);
        Assert.Equal(100m, payment.Amount);
        Assert.Equal(150m, payment.ReceivedAmount);
        Assert.Equal(50m, payment.ChangeAmount);
    }

    [Fact]
    public async Task Pay_WhenReceiptPartiallyPaid_ShouldStorePayments()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage, acquiringService: new TestAcquiringService());

        await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 40m),
            CancellationToken.None);
        await PayByCardThroughAcquiringAsync(controller, receipt.LocalReceiptId, 60m);

        var payments = await storage.GetReceiptPaymentsAsync(receipt.LocalReceiptId, CancellationToken.None);

        Assert.Equal(2, payments.Count);
        Assert.Contains(payments, x => x.PaymentType == "Cash" && x.Amount == 40m);
        Assert.Contains(payments, x => x.PaymentType == "Card" && x.Amount == 60m);
    }

    [Fact]
    public async Task Pay_WhenGiftCertificateWithoutCode_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage, acquiringService: new TestAcquiringService());

        var result = await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "GiftCertificate", 100m),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Введите код сертификата", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task Pay_WhenGiftCertificateBalanceMoreThanRemaining_ShouldCreditRemainingAndBurnRest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage, request =>
        {
            if (request.RequestUri?.AbsolutePath == "/api/gift-certificates/validate")
            {
                return StubHttpMessageHandler.Json(
                    HttpStatusCode.OK,
                    "{\"code\":\"CERT-1000\",\"initialAmount\":1000,\"balance\":1000,\"status\":\"Active\",\"amount\":100,\"creditedAmount\":100,\"willBurnAmount\":900,\"isValid\":true,\"message\":\"Остаток сертификата сгорит после подтверждения чека\"}");
            }

            return CreateConfirmResponse();
        });

        var result = await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "GiftCertificate", 100m, "CERT-1000"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<PayReceiptResponse>(ok.Value);
        Assert.Equal("Paid", response.Receipt.Status);
        Assert.Equal(100m, response.CreditedAmount);
        Assert.Equal(900m, response.BurnedAmount);
        Assert.Equal(100m, response.Receipt.PaidAmount);
        var payment = Assert.Single(response.Receipt.Payments);
        Assert.Equal("CERT-1000", payment.CertificateCode);
        Assert.Equal(100m, payment.Amount);
        Assert.Equal(900m, payment.BurnedAmount);
    }

    [Fact]
    public async Task Pay_WhenGiftCertificateBalanceLessThanRemaining_ShouldCreditBalanceAndLeaveRest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage, request =>
        {
            if (request.RequestUri?.AbsolutePath == "/api/gift-certificates/validate")
            {
                return StubHttpMessageHandler.Json(
                    HttpStatusCode.OK,
                    "{\"code\":\"CERT-50\",\"initialAmount\":50,\"balance\":50,\"status\":\"Active\",\"amount\":100,\"creditedAmount\":50,\"willBurnAmount\":0,\"isValid\":true,\"message\":\"Сертификат доступен для оплаты\"}");
            }

            return CreateConfirmResponse();
        });

        var result = await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "GiftCertificate", 100m, "CERT-50"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<PayReceiptResponse>(ok.Value);
        Assert.Equal("PartiallyPaid", response.Receipt.Status);
        Assert.Equal(50m, response.CreditedAmount);
        Assert.Equal(50m, response.RemainingAmountAfterPayment);
        Assert.Equal(50m, response.Receipt.PaidAmount);
    }

    [Fact]
    public async Task ConfirmPaid_WhenReceiptPartiallyPaid_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage);
        await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 40m),
            CancellationToken.None);

        var result = await controller.ConfirmPaid(
            TestDataFactory.CreateConfirmPaidRequest(receipt.LocalReceiptId),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Сначала оплатите чек", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task ConfirmPaid_WhenReceiptFullyPaid_ShouldConfirmReceipt()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage, acquiringService: new TestAcquiringService());
        await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 40m),
            CancellationToken.None);
        await PayByCardThroughAcquiringAsync(controller, receipt.LocalReceiptId, 60m);

        var result = await controller.ConfirmPaid(
            TestDataFactory.CreateConfirmPaidRequest(receipt.LocalReceiptId),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<ConfirmReceiptResponse>(ok.Value);
        Assert.Equal("Confirmed", response.Receipt.Status);
    }

    [Fact]
    public async Task ConfirmPaid_WhenReceiptFullyPaid_ShouldCallErpConfirmEndpointWithPaymentData()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        string? path = null;
        string? body = null;
        var controller = CreateController(storage, request =>
        {
            path = request.RequestUri?.AbsolutePath;
            body = request.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            return CreateConfirmResponse();
        }, acquiringService: new TestAcquiringService());
        await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 40m),
            CancellationToken.None);
        await PayByCardThroughAcquiringAsync(controller, receipt.LocalReceiptId, 60m);

        var result = await controller.ConfirmPaid(
            TestDataFactory.CreateConfirmPaidRequest(receipt.LocalReceiptId),
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("/api/sales/confirm", path);
        Assert.NotNull(body);
        Assert.Contains("\"receiptId\":1001", body!);
        Assert.Contains($"\"localReceiptId\":\"{receipt.LocalReceiptId}\"", body!);
        Assert.Contains("\"paymentType\":\"Mixed\"", body!);
        Assert.Contains("\"paidAmount\":100", body!);
        Assert.Contains("\"finalAmount\":100", body!);
    }

    [Fact]
    public async Task ConfirmPaid_WhenReceiptHasNoErpReceiptId_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var entity = await db.LocalReceipts.FirstAsync(x => x.LocalReceiptId == receipt.LocalReceiptId);
        entity.ErpReceiptId = 0;
        await db.SaveChangesAsync();
        var controller = CreateController(storage);
        await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 100m),
            CancellationToken.None);

        var result = await controller.ConfirmPaid(
            TestDataFactory.CreateConfirmPaidRequest(receipt.LocalReceiptId),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("У чека нет ERP ID, нельзя подтвердить оплату", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task ConfirmPaid_WhenReceiptFailed_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        await storage.MarkReceiptFailedAsync(receipt.LocalReceiptId, "Ошибка расчёта", CancellationToken.None);
        var controller = CreateController(storage);

        var result = await controller.ConfirmPaid(
            TestDataFactory.CreateConfirmPaidRequest(receipt.LocalReceiptId),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Чек в ошибочном статусе, оплату подтвердить нельзя", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task CancelDraftReceipt_ShouldMarkReceiptCancelled()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var shift = await OpenShiftAsync(storage);
        var draft = await storage.CreateDraftReceiptAsync(
            TestDataFactory.CreateDraftReceiptRequest(null),
            shift.ShiftId,
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);
        var controller = CreateController(storage);

        var result = await controller.CancelReceipt(draft.LocalReceiptId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<CancelReceiptResponse>(ok.Value);
        Assert.Equal("RolledBack", response.Receipt.Status);
    }

    [Fact]
    public async Task CancelReadyForPaymentReceipt_ShouldCallRollback()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var rollbackWasCalled = false;
        var controller = CreateController(storage, request =>
        {
            if (request.RequestUri?.AbsolutePath == "/api/sales/rollback")
            {
                rollbackWasCalled = true;
                return StubHttpMessageHandler.Json(
                    HttpStatusCode.OK,
                    JsonSerializer.Serialize(new WorkflowResult
                    {
                        ReceiptId = receipt.ErpReceiptId,
                        Status = "RolledBack",
                        Message = "Откат выполнен"
                    }));
            }

            return CreateConfirmResponse();
        });

        var result = await controller.CancelReceipt(receipt.LocalReceiptId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<CancelReceiptResponse>(ok.Value);
        Assert.True(rollbackWasCalled);
        Assert.Equal("RolledBack", response.Receipt.Status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public async Task Pay_WhenAmountIsZeroOrNegative_ShouldReturnBadRequest(decimal amount)
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage);

        var result = await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", amount),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Введите сумму, которую дал покупатель", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task Pay_WhenReceiptAlreadyPaid_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage);
        await controller.Pay(TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 100m), CancellationToken.None);

        var result = await controller.Pay(
            TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 100m),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Чек уже оплачен", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task CreateCardPayment_WhenAcquiringReturnsUrl_ShouldCreatePendingExternalPayment()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage, acquiringService: new TestAcquiringService());

        var result = await controller.CreateCardPayment(
            receipt.LocalReceiptId,
            new CreateCardPaymentRequest(100m),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<CreateCardPaymentResponse>(ok.Value);
        Assert.Equal("Stripe", response.Provider);
        Assert.Equal(response.PaymentId, response.ProviderSessionId);
        Assert.Equal("Pending", response.Status);
        Assert.Equal(100m, response.Amount);
        Assert.StartsWith("https://", response.CheckoutUrl);
    }

    [Fact]
    public async Task CreateCardPayment_WhenStripeDisabled_ShouldReturnReadableError()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage, acquiringService: new DisabledStripeAcquiringService());

        var result = await controller.CreateCardPayment(
            receipt.LocalReceiptId,
            new CreateCardPaymentRequest(100m),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Эквайринг Stripe не настроен", AssertHelper.GetError(result));
    }

    [Fact]
    public async Task GetCardPaymentStatus_WhenPending_ShouldNotAddPayment()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var acquiring = new TestAcquiringService { StatusToReturn = "Pending" };
        var controller = CreateController(storage, acquiringService: acquiring);
        var created = await CreateCardPaymentAsync(controller, receipt.LocalReceiptId, 100m);

        var result = await controller.GetCardPaymentStatus(created.PaymentId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<CardPaymentStatusResponse>(ok.Value);
        Assert.False(response.Paid);
        Assert.Equal("Pending", response.Status);
        Assert.Empty(response.Receipt!.Payments);
    }

    [Fact]
    public async Task GetCardPaymentStatus_WhenSucceeded_ShouldAddPaymentOnlyOnce()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var acquiring = new TestAcquiringService { StatusToReturn = "Succeeded" };
        var controller = CreateController(storage, acquiringService: acquiring);
        var created = await CreateCardPaymentAsync(controller, receipt.LocalReceiptId, 100m);

        await controller.GetCardPaymentStatus(created.PaymentId, CancellationToken.None);
        var result = await controller.GetCardPaymentStatus(created.PaymentId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<CardPaymentStatusResponse>(ok.Value);
        Assert.True(response.Paid);
        Assert.Equal("Paid", response.Receipt!.Status);
        var payment = Assert.Single(response.Receipt.Payments);
        Assert.Equal("Card", payment.PaymentType);
        Assert.Equal("Stripe", payment.ExternalProvider);
        Assert.Equal(created.PaymentId, payment.ExternalPaymentId);
    }

    [Fact]
    public async Task GetCardPaymentStatus_WhenCanceled_ShouldNotAddPayment()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var acquiring = new TestAcquiringService { StatusToReturn = "Canceled" };
        var controller = CreateController(storage, acquiringService: acquiring);
        var created = await CreateCardPaymentAsync(controller, receipt.LocalReceiptId, 100m);

        var result = await controller.GetCardPaymentStatus(created.PaymentId, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<CardPaymentStatusResponse>(ok.Value);
        Assert.False(response.Paid);
        Assert.Equal("Canceled", response.Status);
        Assert.Empty(response.Receipt!.Payments);
    }

    [Fact]
    public async Task CreateCardPayment_WhenReceiptAlreadyPaid_ShouldReturnBadRequest()
    {
        using var scope = new LocalDbTestScope();
        await using var db = scope.CreateDbContext();
        var storage = scope.CreateStorage(db);
        var receipt = await CreateReadyReceiptAsync(storage);
        var controller = CreateController(storage, acquiringService: new TestAcquiringService());
        await controller.Pay(TestDataFactory.CreatePayRequest(receipt.LocalReceiptId, "Cash", 100m), CancellationToken.None);

        var result = await controller.CreateCardPayment(
            receipt.LocalReceiptId,
            new CreateCardPaymentRequest(100m),
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Чек уже оплачен", AssertHelper.GetError(result));
    }

    private static async Task<LocalReceipt> CreateReadyReceiptAsync(ILocalCashDeskStorage storage)
    {
        var shift = await OpenShiftAsync(storage);
        return await storage.SaveCalculatedReceiptAsync(
            TestDataFactory.CreateCalculateRequest(),
            TestDataFactory.CreateCalculateResult(),
            shift.ShiftId,
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);
    }

    private static async Task<CashDeskServer.Api.Models.Shifts.CashShift> OpenShiftAsync(ILocalCashDeskStorage storage)
    {
        return await storage.OpenShiftAsync(
            TestDataFactory.CashierLogin,
            TestDataFactory.CashierName,
            TestDataFactory.WorkstationCode,
            CancellationToken.None);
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

        var config = new ConfigurationBuilder().Build();

        return new CashController(
            erp,
            session,
            storage,
            new WorkstationCodeProvider(config),
            acquiringService ?? new TestAcquiringService());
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

    private static async Task<CardPaymentStatusResponse> PayByCardThroughAcquiringAsync(
        CashController controller,
        string localReceiptId,
        decimal amount)
    {
        var created = await CreateCardPaymentAsync(controller, localReceiptId, amount);
        var statusResult = await controller.GetCardPaymentStatus(created.PaymentId, CancellationToken.None);
        var ok = Assert.IsType<OkObjectResult>(statusResult);
        return Assert.IsType<CardPaymentStatusResponse>(ok.Value);
    }

    private static HttpResponseMessage CreateConfirmResponse()
    {
        return StubHttpMessageHandler.Json(
            HttpStatusCode.OK,
            JsonSerializer.Serialize(TestDataFactory.CreateConfirmedWorkflowResult()));
    }

    private sealed class TestAcquiringService : IStripeAcquiringService
    {
        private int _counter;

        public string StatusToReturn { get; set; } = "Succeeded";

        public Task<StripeCheckoutPayment> CreateCheckoutSessionAsync(
            LocalReceipt receipt,
            decimal amount,
            CancellationToken cancellationToken)
        {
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
            return Task.FromResult(new StripeCheckoutPaymentStatus(
                "Stripe",
                providerSessionId,
                StatusToReturn == "Succeeded" ? "pi_test_123" : null,
                StatusToReturn,
                StatusToReturn == "Succeeded",
                StatusToReturn == "Succeeded" ? DateTime.UtcNow : null,
                StatusToReturn == "Canceled" ? "Платёж отменён" : null));
        }
    }
}
