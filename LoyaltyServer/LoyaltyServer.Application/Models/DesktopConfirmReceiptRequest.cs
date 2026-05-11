using LoyaltyServer.Application.Common.Validation;

namespace LoyaltyServer.Application.Models;

public sealed record DesktopConfirmReceiptRequest(
    int ReceiptId,
    string WorkstationCode,
    string? CorrelationId = null,
    string? LocalReceiptId = null,
    string? PaymentType = null,
    decimal? PaidAmount = null,
    decimal? FinalAmount = null,
    DateTime? PaidAt = null,
    string? CashierLogin = null,
    string? CashierName = null) : IValidatableRequest
{
    public void Validate()
    {
        ValidationRules.Positive(ReceiptId, "Идентификатор чека обязателен.");
        ValidationRules.Required(WorkstationCode, "Код рабочего места обязателен.");
        if (PaidAmount is < 0)
        {
            throw new LoyaltyServer.Application.Common.Exceptions.ValidationExceptionEx("Оплаченная сумма не может быть отрицательной.");
        }
        if (FinalAmount is < 0)
        {
            throw new LoyaltyServer.Application.Common.Exceptions.ValidationExceptionEx("Итоговая сумма не может быть отрицательной.");
        }
    }
}
