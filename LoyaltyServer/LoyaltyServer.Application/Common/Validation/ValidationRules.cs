using LoyaltyServer.Application.Common.Exceptions;

namespace LoyaltyServer.Application.Common.Validation;

public static class ValidationRules
{
    public static void Required(string? value, string message)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ValidationExceptionEx(message);
        }
    }

    public static void NonNegative(decimal value, string message)
    {
        if (value < 0)
        {
            throw new ValidationExceptionEx(message);
        }
    }

    public static void Positive(decimal value, string message)
    {
        if (value <= 0)
        {
            throw new ValidationExceptionEx(message);
        }
    }

    public static void Positive(int value, string message)
    {
        if (value <= 0)
        {
            throw new ValidationExceptionEx(message);
        }
    }

    public static void Percent(decimal value, string message)
    {
        if (value < 0 || value > 100)
        {
            throw new ValidationExceptionEx(message);
        }
    }

    public static void DateRange(DateTime? fromUtc, DateTime? toUtc, string message)
    {
        if (fromUtc.HasValue && toUtc.HasValue && toUtc.Value <= fromUtc.Value)
        {
            throw new ValidationExceptionEx(message);
        }
    }

    public static void OneOf(string? value, string fieldName, params string[] allowed)
    {
        if (string.IsNullOrWhiteSpace(value) || !allowed.Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            throw new ValidationExceptionEx($"Поле '{fieldName}' должно иметь одно из значений: {string.Join(", ", allowed)}.");
        }
    }
}
