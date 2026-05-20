using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using CashDeskDesktop.App.Api;
using CashDeskDesktop.App.Forms;
using CashDeskDesktop.App.Models;
using Xunit;

namespace TradingHallTests.CashDeskDesktopTests.UnitTests;

public sealed class PaymentFormStripeRecoveryTests
{
    [Fact]
    public void PaymentForm_WhenStripeWaitingStateEnabled_ShouldDisablePaymentInputs()
    {
        using var form = CreatePaymentForm();

        InvokeNonPublicInstanceMethod(form, "SetStripeWaitingState", true);

        Assert.False(GetField<NumericUpDown>(form, "_amountBox").Enabled);
        Assert.False(GetField<ComboBox>(form, "_paymentTypeBox").Enabled);
        Assert.False(GetField<Button>(form, "_addPaymentButton").Enabled);
    }

    [Fact]
    public void PaymentForm_WhenStripeWaitingStateRestored_ShouldAllowCashPayment()
    {
        using var form = CreatePaymentForm();
        var paymentTypeBox = GetField<ComboBox>(form, "_paymentTypeBox");

        paymentTypeBox.SelectedIndex = 0;
        InvokeNonPublicInstanceMethod(form, "SetStripeWaitingState", true);
        InvokeNonPublicInstanceMethod(form, "RestorePaymentInputState");

        Assert.True(GetField<NumericUpDown>(form, "_amountBox").Enabled);
        Assert.True(paymentTypeBox.Enabled);
        Assert.True(GetField<Button>(form, "_addPaymentButton").Enabled);
    }

    [Fact]
    public void PaymentForm_WhenStripeWaitingStateRestored_ShouldAllowGiftCertificatePayment()
    {
        using var form = CreatePaymentForm();
        var paymentTypeBox = GetField<ComboBox>(form, "_paymentTypeBox");

        paymentTypeBox.SelectedIndex = 2;
        InvokeNonPublicInstanceMethod(form, "SetStripeWaitingState", true);
        InvokeNonPublicInstanceMethod(form, "RestorePaymentInputState");

        Assert.True(paymentTypeBox.Enabled);
        Assert.True(GetField<TextBox>(form, "_certificateCodeBox").Enabled);
        Assert.True(GetField<Button>(form, "_addPaymentButton").Enabled);
    }

    [Theory]
    [InlineData("Canceled")]
    [InlineData("Expired")]
    [InlineData("Failed")]
    [InlineData("AlreadyPaid")]
    [InlineData("Ignored")]
    [InlineData("Conflict")]
    public void PaymentForm_WhenStripeStatusTerminal_ShouldStopPolling(string status)
    {
        var method = typeof(PaymentForm).GetMethod("IsTerminalStripeStatus", BindingFlags.Static | BindingFlags.NonPublic);

        var result = Assert.IsType<bool>(method!.Invoke(null, new object?[] { status }));

        Assert.True(result);
    }

    private static PaymentForm CreatePaymentForm()
    {
        var httpClient = new HttpClient(new TestHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { })
        }))
        {
            BaseAddress = new Uri("http://localhost")
        };

        return new PaymentForm(
            new CashDeskApiClient(httpClient),
            new LocalReceiptDto
            {
                LocalReceiptId = "local-1",
                ShiftId = "shift-1",
                Status = "ReadyForPayment",
                FinalAmount = 100m,
                PaidAmount = 0m,
                WorkstationCode = "WS-TEST-01",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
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
}
