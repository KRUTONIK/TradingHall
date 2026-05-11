using LoyaltyServer.Application.Common.Validation;

namespace LoyaltyServer.Application.Models;

public sealed record CashierLoginRequest(string Login, string Password) : IValidatableRequest
{
    public void Validate()
    {
        ValidationRules.Required(Login, "Логин обязателен.");
        ValidationRules.Required(Password, "Пароль обязателен.");
    }
}
