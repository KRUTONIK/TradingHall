using LoyaltyServer.Application.Common.Validation;

namespace LoyaltyServer.Application.Models;

public sealed record ConfirmReceiptCommand(int ReceiptId, string WorkstationCode) : IValidatableRequest
{
    public void Validate()
    {
        ValidationRules.Positive(ReceiptId, "Идентификатор чека обязателен.");
        ValidationRules.Required(WorkstationCode, "Код рабочего места обязателен.");
    }
}
