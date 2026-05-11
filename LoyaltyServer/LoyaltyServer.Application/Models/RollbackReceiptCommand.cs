using LoyaltyServer.Application.Common.Validation;

namespace LoyaltyServer.Application.Models;

public sealed record RollbackReceiptCommand(int ReceiptId, string WorkstationCode, string Reason) : IValidatableRequest
{
    public void Validate()
    {
        ValidationRules.Positive(ReceiptId, "Идентификатор чека обязателен.");
        ValidationRules.Required(WorkstationCode, "Код рабочего места обязателен.");
        ValidationRules.Required(Reason, "Причина отмены обязательна.");
    }
}
