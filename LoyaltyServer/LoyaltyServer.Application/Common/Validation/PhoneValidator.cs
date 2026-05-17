using System.Text.RegularExpressions;
using LoyaltyServer.Application.Common.Exceptions;

namespace LoyaltyServer.Application.Common.Validation;

public static class PhoneValidator
{
    private static readonly Regex PhoneRegex = new(@"^\+7\d{10}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static void EnsureValid(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            throw new ValidationExceptionEx("Номер телефона обязателен.");
        }

        var normalized = phone.Trim();
        if (!string.Equals(normalized, phone, StringComparison.Ordinal) || !PhoneRegex.IsMatch(normalized))
        {
            throw new ValidationExceptionEx("Номер телефона должен быть указан в формате +79990001122.");
        }
    }
}
