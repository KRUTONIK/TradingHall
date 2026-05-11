using LoyaltyServer.Application.Common.Validation;

namespace LoyaltyServer.Application.Models;

public sealed record EnsureWorkstationRequest(string WorkstationCode, string MachineName, string ClientType = "loyalty-desktop") : IValidatableRequest
{
    public void Validate()
    {
        ValidationRules.Required(WorkstationCode, "Код рабочего места обязателен.");
        ValidationRules.Required(MachineName, "Имя компьютера обязательно.");
    }
}
