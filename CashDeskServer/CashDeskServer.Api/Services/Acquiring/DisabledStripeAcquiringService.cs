using CashDeskServer.Api.Models.Cash;

namespace CashDeskServer.Api.Services.Acquiring;

public sealed class DisabledStripeAcquiringService : IStripeAcquiringService
{
    public Task<StripeCheckoutPayment> CreateCheckoutSessionAsync(
        LocalReceipt receipt,
        decimal amount,
        CancellationToken cancellationToken)
    {
        throw new InvalidOperationException("Эквайринг Stripe не настроен");
    }

    public Task<StripeCheckoutPaymentStatus> GetCheckoutSessionStatusAsync(
        string providerSessionId,
        CancellationToken cancellationToken)
    {
        throw new InvalidOperationException("Эквайринг Stripe не настроен");
    }
}
