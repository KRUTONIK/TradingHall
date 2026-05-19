using CashDeskServer.Api.Models.Cash;

namespace CashDeskServer.Api.Services.Acquiring;

public interface IStripeAcquiringService
{
    Task<StripeCheckoutPayment> CreateCheckoutSessionAsync(
        LocalReceipt receipt,
        decimal amount,
        CancellationToken cancellationToken);

    Task<StripeCheckoutPaymentStatus> GetCheckoutSessionStatusAsync(
        string providerSessionId,
        CancellationToken cancellationToken);
}

public sealed record StripeCheckoutPayment(
    string Provider,
    string ProviderSessionId,
    string? ProviderPaymentIntentId,
    string Status,
    decimal Amount,
    string Currency,
    string CheckoutUrl,
    DateTime CreatedAt,
    string? ErrorMessage = null);

public sealed record StripeCheckoutPaymentStatus(
    string Provider,
    string ProviderSessionId,
    string? ProviderPaymentIntentId,
    string Status,
    bool Paid,
    DateTime? PaidAt,
    string? ErrorMessage = null);
