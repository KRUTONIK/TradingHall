namespace CashDeskServer.Api.Services.Acquiring;

public sealed class StripeAcquiringOptions
{
    public bool Enabled { get; set; }
    public string SecretKey { get; set; } = string.Empty;
    public string Currency { get; set; } = "rub";
    public string SuccessUrl { get; set; } =
        "http://10.30.102.197:8083/api/payments/stripe/success?session_id={CHECKOUT_SESSION_ID}";
    public string CancelUrl { get; set; } =
        "http://10.30.102.197:8083/api/payments/stripe/cancel?session_id={CHECKOUT_SESSION_ID}";
}
