using LoyaltyServer.Application.Common.Exceptions;

namespace LoyaltyServer.Application.Common.Validation;

public static class PhoneValidator
{
    public static void EnsureValid(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            throw new ValidationExceptionEx("Номер телефона обязателен.");
        }

        var normalized = phone.Trim();
        if (normalized.Length < 10 || normalized.Length > 20)
        {
            throw new ValidationExceptionEx("Номер телефона должен содержать от 10 до 20 символов.");
        }

        for (var i = 0; i < normalized.Length; i++)
        {
            var ch = normalized[i];
            if (!char.IsDigit(ch) && !(i == 0 && ch == '+'))
            {
                throw new ValidationExceptionEx("Номер телефона может содержать только цифры и знак '+' в начале.");
            }
        }
    }
}
