using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Common.Validation;
using LoyaltyServer.Application.Models;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class RequestValidationContractTests
{
    [Fact]
    public void Every_command_request_model_that_requires_validation_should_implement_contract()
    {
        var requestTypes = typeof(CustomerRegisterRequest).Assembly.GetTypes()
            .Where(type => type.Namespace == "LoyaltyServer.Application.Models")
            .Where(type => type.Name.EndsWith("Request", StringComparison.Ordinal) || type.Name.EndsWith("Command", StringComparison.Ordinal))
            .Where(type => type.Name is not nameof(RecoverCardRequest))
            .ToList();

        Assert.NotEmpty(requestTypes);
        Assert.All(requestTypes, type => Assert.True(
            typeof(IValidatableRequest).IsAssignableFrom(type),
            $"{type.Name} должен реализовывать IValidatableRequest."));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123")]
    [InlineData("+7999+001122")]
    [InlineData("+7999000A122")]
    [InlineData("+799900011223344556677")]
    public void Phone_validator_should_reject_invalid_phone_values(string phone)
    {
        Assert.Throws<ValidationExceptionEx>(() => PhoneValidator.EnsureValid(phone));
    }

    [Theory]
    [InlineData("+79990001122")]
    [InlineData("79990001122")]
    [InlineData("1234567890")]
    public void Phone_validator_should_accept_valid_phone_values(string phone)
    {
        PhoneValidator.EnsureValid(phone);
    }

    [Theory]
    [InlineData("", "Иван")]
    [InlineData("+79990001122", "")]
    [InlineData("+79990001122", "   ")]
    public void Customer_registration_request_should_validate_required_fields(string phone, string name)
    {
        var request = new CustomerRegisterRequest(phone, name);
        Assert.Throws<ValidationExceptionEx>(request.EnsureValid);
    }

    [Fact]
    public void Calculate_command_should_reject_receipt_total_mismatch()
    {
        var command = new CalculateLoyaltyCommand(
            1,
            1,
            "POS-01",
            "+79990001122",
            100m,
            null,
            0m,
            "WS-01",
            new[] { new SaleItemDto(1, 1m, 99.98m, 10) });

        Assert.Throws<ValidationExceptionEx>(command.EnsureValid);
    }

    [Theory]
    [InlineData(0, 1, 100)]
    [InlineData(1, 0, 100)]
    [InlineData(1, 1, 0)]
    [InlineData(1, 1, -10)]
    public void Sale_item_should_reject_non_positive_values(int productId, decimal quantity, decimal price)
    {
        var item = new SaleItemDto(productId, quantity, price, 1);
        Assert.Throws<ValidationExceptionEx>(item.EnsureValid);
    }

    [Theory]
    [InlineData("Percent", -0.01)]
    [InlineData("Percent", 100.01)]
    [InlineData("Fixed", -1)]
    public void Offer_request_should_validate_discount_value_by_type(string discountType, decimal discountValue)
    {
        var request = ValidOffer() with
        {
            DiscountType = discountType,
            DiscountValue = discountValue
        };

        Assert.Throws<ValidationExceptionEx>(request.EnsureValid);
    }

    [Theory]
    [InlineData("Percent", -0.01)]
    [InlineData("Percent", 100.01)]
    [InlineData("Fixed", -1)]
    public void Offer_request_should_validate_bonus_value_by_type(string bonusType, decimal bonusValue)
    {
        var request = ValidOffer() with
        {
            BonusAccrualType = bonusType,
            BonusValue = bonusValue
        };

        Assert.Throws<ValidationExceptionEx>(request.EnsureValid);
    }

    [Fact]
    public void Offer_request_should_require_target_product_for_product_offer()
    {
        var request = ValidOffer() with { Applicability = "Product", TargetProductId = null };
        Assert.Throws<ValidationExceptionEx>(request.EnsureValid);
    }

    [Fact]
    public void Offer_request_should_require_target_category_for_category_offer()
    {
        var request = ValidOffer() with { Applicability = "Category", TargetCategoryId = null };
        Assert.Throws<ValidationExceptionEx>(request.EnsureValid);
    }

    [Theory]
    [InlineData("Unknown", "Fixed", "AllReceipt")]
    [InlineData("Draft", "Fixed", "AllReceipt")]
    [InlineData("Active", "Unknown", "AllReceipt")]
    [InlineData("Active", "Fixed", "Unknown")]
    public void Offer_request_should_reject_unknown_enum_like_values(string status, string discountType, string applicability)
    {
        var request = ValidOffer() with
        {
            StatusType = status,
            DiscountType = discountType,
            Applicability = applicability
        };

        Assert.Throws<ValidationExceptionEx>(request.EnsureValid);
    }

    [Fact]
    public void Offer_request_should_accept_valid_percent_offer()
    {
        var request = ValidOffer() with
        {
            DiscountType = "Percent",
            DiscountValue = 15m,
            BonusAccrualType = "Percent",
            BonusValue = 3m
        };

        request.EnsureValid();
    }

    [Fact]
    public void Adjust_balance_request_should_reject_zero_delta()
    {
        var request = new AdjustBalanceRequest("+79990001122", 0m, "Причина");
        Assert.Throws<ValidationExceptionEx>(request.EnsureValid);
    }

    [Fact]
    public void Rollback_command_should_require_reason()
    {
        var request = new RollbackReceiptCommand(1, "WS-01", "");
        Assert.Throws<ValidationExceptionEx>(request.EnsureValid);
    }

    private static CreateOfferRequest ValidOffer() => new(
        "Active",
        null,
        null,
        "Акция",
        "Описание",
        DateTime.UtcNow.AddDays(-1),
        DateTime.UtcNow.AddDays(1),
        "Fixed",
        10m,
        "Fixed",
        1m,
        "AllReceipt",
        null,
        null,
        0m);
}
