using LoyaltyServer.Application.Common.Validation;

namespace LoyaltyServer.Application.Models;

public sealed record SaleItemDto(int ProductId, decimal Quantity, decimal Price, int? CategoryId = null) : IValidatableRequest
{
    public void Validate()
    {
        ValidationRules.Positive(ProductId, "Идентификатор товара должен быть положительным.");
        ValidationRules.Positive(Quantity, "Количество товара должно быть больше нуля.");
        ValidationRules.Positive(Price, "Цена товара должна быть больше нуля.");
        if (CategoryId is <= 0)
        {
            throw new LoyaltyServer.Application.Common.Exceptions.ValidationExceptionEx("Идентификатор категории должен быть положительным.");
        }
    }
}
