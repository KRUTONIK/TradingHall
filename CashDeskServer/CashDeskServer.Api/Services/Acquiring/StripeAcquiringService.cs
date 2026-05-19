using CashDeskServer.Api.Models.Cash;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace CashDeskServer.Api.Services.Acquiring;

public sealed class StripeAcquiringService : IStripeAcquiringService
{
    private readonly StripeAcquiringOptions _options;
    private readonly ILogger<StripeAcquiringService> _logger;
    private readonly SessionService _sessions = new();

    public StripeAcquiringService(
        IOptions<StripeAcquiringOptions> options,
        ILogger<StripeAcquiringService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<StripeCheckoutPayment> CreateCheckoutSessionAsync(
        LocalReceipt receipt,
        decimal amount,
        CancellationToken cancellationToken)
    {
        EnsureConfigured();

        var sessionOptions = new SessionCreateOptions
        {
            Mode = "payment",
            PaymentMethodTypes = ["card"],
            SuccessUrl = _options.SuccessUrl,
            CancelUrl = _options.CancelUrl,
            LineItems =
            [
                new SessionLineItemOptions
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = GetCurrency(),
                        UnitAmount = ToMinorUnits(amount),
                        ProductData = new SessionLineItemPriceDataProductDataOptions
                        {
                            Name = $"Оплата чека {receipt.LocalReceiptId}"
                        }
                    }
                }
            ],
            Metadata = new Dictionary<string, string>
            {
                ["localReceiptId"] = receipt.LocalReceiptId,
                ["workstationCode"] = receipt.WorkstationCode,
                ["erpReceiptId"] = receipt.ErpReceiptId.ToString(),
                ["provider"] = "CashDesk"
            }
        };

        var requestOptions = new RequestOptions
        {
            ApiKey = _options.SecretKey.Trim(),
            IdempotencyKey = $"cashdesk-card-{receipt.LocalReceiptId}-{Guid.NewGuid():N}"
        };

        try
        {
            _logger.LogInformation(
                "Создаём Stripe Checkout Session: localReceiptId={LocalReceiptId}, amount={Amount}, currency={Currency}",
                receipt.LocalReceiptId,
                amount,
                GetCurrency());

            var session = await _sessions.CreateAsync(sessionOptions, requestOptions, cancellationToken);
            if (string.IsNullOrWhiteSpace(session.Url))
            {
                throw new InvalidOperationException("Stripe не вернул ссылку на оплату");
            }

            return new StripeCheckoutPayment(
                "Stripe",
                session.Id,
                session.PaymentIntentId,
                NormalizeStatus(session.Status, session.PaymentStatus),
                amount,
                GetCurrency(),
                session.Url,
                session.Created == default ? DateTime.UtcNow : session.Created);
        }
        catch (StripeException ex)
        {
            var message = ex.StripeError?.Message ?? ex.Message;
            _logger.LogWarning(
                ex,
                "Stripe вернул ошибку при создании Checkout Session: localReceiptId={LocalReceiptId}, message={Message}",
                receipt.LocalReceiptId,
                message);
            throw new InvalidOperationException($"Не удалось создать платёж Stripe: {message}");
        }
    }

    public async Task<StripeCheckoutPaymentStatus> GetCheckoutSessionStatusAsync(
        string providerSessionId,
        CancellationToken cancellationToken)
    {
        EnsureConfigured();

        try
        {
            var session = await _sessions.GetAsync(
                providerSessionId,
                options: null,
                requestOptions: new RequestOptions { ApiKey = _options.SecretKey.Trim() },
                cancellationToken);

            var status = NormalizeStatus(session.Status, session.PaymentStatus);
            var paid = string.Equals(session.PaymentStatus, "paid", StringComparison.OrdinalIgnoreCase);
            var message = status switch
            {
                "Canceled" => "Платёж отменён или истёк",
                "Failed" => "Не удалось проверить платёж Stripe",
                _ => null
            };

            return new StripeCheckoutPaymentStatus(
                "Stripe",
                session.Id,
                session.PaymentIntentId,
                status,
                paid,
                paid ? DateTime.UtcNow : null,
                message);
        }
        catch (StripeException ex)
        {
            var message = ex.StripeError?.Message ?? ex.Message;
            _logger.LogWarning(
                ex,
                "Stripe вернул ошибку при проверке Checkout Session: sessionId={SessionId}, message={Message}",
                providerSessionId,
                message);

            return new StripeCheckoutPaymentStatus(
                "Stripe",
                providerSessionId,
                null,
                "Failed",
                false,
                null,
                $"Не удалось проверить платёж Stripe: {message}");
        }
    }

    private void EnsureConfigured()
    {
        if (!_options.Enabled || string.IsNullOrWhiteSpace(_options.SecretKey))
        {
            throw new InvalidOperationException("Эквайринг Stripe не настроен");
        }

        var testKeyPrefix = string.Concat("sk", "_", "test", "_");
        if (!_options.SecretKey.Trim().StartsWith(testKeyPrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Для учебного проекта нужен Stripe secret key из Test Mode");
        }
    }

    private string GetCurrency()
    {
        return string.IsNullOrWhiteSpace(_options.Currency)
            ? "rub"
            : _options.Currency.Trim().ToLowerInvariant();
    }

    private static long ToMinorUnits(decimal amount)
    {
        return decimal.ToInt64(decimal.Round(amount * 100m, 0, MidpointRounding.AwayFromZero));
    }

    private static string NormalizeStatus(string? sessionStatus, string? paymentStatus)
    {
        if (string.Equals(paymentStatus, "paid", StringComparison.OrdinalIgnoreCase))
        {
            return "Succeeded";
        }

        return sessionStatus?.Trim().ToLowerInvariant() switch
        {
            "expired" => "Expired",
            "canceled" => "Canceled",
            "open" => "Pending",
            "complete" => "Pending",
            null or "" => "Pending",
            _ => "Failed"
        };
    }
}
