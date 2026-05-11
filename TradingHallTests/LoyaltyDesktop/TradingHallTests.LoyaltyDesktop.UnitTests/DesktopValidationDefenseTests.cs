using LoyaltyDesktop.Core;
using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class DesktopValidationDefenseTests
{
    private readonly InputValidator _validator = new();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123")]
    [InlineData("+7999+001122")]
    [InlineData("+7999000A122")]
    public void Validate_phone_should_protect_forms_from_invalid_values(string phone)
    {
        Assert.Throws<DesktopApiException>(() => _validator.ValidatePhone(phone));
    }

    [Theory]
    [InlineData("", "pass")]
    [InlineData("cashier", "")]
    [InlineData("   ", "   ")]
    public void Validate_login_should_reject_empty_credentials(string login, string password)
    {
        Assert.Throws<DesktopApiException>(() => _validator.ValidateLogin(login, password));
    }

    [Theory]
    [InlineData("+79990001122", "")]
    [InlineData("", "Иван")]
    public void Validate_registration_should_reject_incomplete_customer_form(string phone, string name)
    {
        Assert.Throws<DesktopApiException>(() => _validator.ValidateCustomerRegistration(phone, name));
    }

    [Theory]
    [InlineData("", "+79990002233", "Иван")]
    [InlineData("+79990001122", "", "Иван")]
    [InlineData("+79990001122", "+79990002233", "")]
    public void Validate_recovery_should_reject_incomplete_recovery_form(string oldPhone, string newPhone, string name)
    {
        Assert.Throws<DesktopApiException>(() => _validator.ValidateCustomerRecovery(oldPhone, name, newPhone));
    }

    [Fact]
    public void Validate_confirmation_code_should_reject_blank_code()
    {
        Assert.Throws<DesktopApiException>(() => _validator.ValidateConfirmationCode("   "));
    }

    [Fact]
    public void Validate_loyalty_calculation_should_reject_empty_receipt_items()
    {
        Assert.Throws<DesktopApiException>(() => _validator.ValidateLoyaltyCalculation("POS-01", 100m, 0m, Array.Empty<PurchaseItemInput>()));
    }

    [Fact]
    public void Validate_loyalty_calculation_should_reject_total_mismatch()
    {
        var items = new[] { new PurchaseItemInput(1, 1m, 99m, 1) };
        Assert.Throws<DesktopApiException>(() => _validator.ValidateLoyaltyCalculation("POS-01", 100m, 0m, items));
    }

    [Theory]
    [InlineData(0, 1, 100, 1)]
    [InlineData(1, 0, 100, 1)]
    [InlineData(1, 1, 0, 1)]
    [InlineData(1, 1, 100, 0)]
    public void Validate_loyalty_calculation_should_reject_bad_item_values(int productId, decimal quantity, decimal price, int categoryId)
    {
        var items = new[] { new PurchaseItemInput(productId, quantity, price, categoryId) };
        var total = quantity * price;
        Assert.Throws<DesktopApiException>(() => _validator.ValidateLoyaltyCalculation("POS-01", total <= 0 ? 1m : total, 0m, items));
    }

    [Fact]
    public void Validate_loyalty_calculation_should_reject_negative_requested_bonuses()
    {
        var items = new[] { new PurchaseItemInput(1, 1m, 100m, 1) };
        Assert.Throws<DesktopApiException>(() => _validator.ValidateLoyaltyCalculation("POS-01", 100m, -1m, items));
    }

    [Theory]
    [InlineData("Percent", -1)]
    [InlineData("Percent", 101)]
    [InlineData("Fixed", -1)]
    public void Validate_offer_should_reject_bad_discount_values(string type, decimal value)
    {
        var offer = ValidOffer() with { DiscountType = type, DiscountValue = value };
        Assert.Throws<DesktopApiException>(() => _validator.ValidateOffer(offer));
    }

    [Theory]
    [InlineData("Percent", -1)]
    [InlineData("Percent", 101)]
    [InlineData("Fixed", -1)]
    public void Validate_offer_should_reject_bad_bonus_values(string type, decimal value)
    {
        var offer = ValidOffer() with { BonusAccrualType = type, BonusValue = value };
        Assert.Throws<DesktopApiException>(() => _validator.ValidateOffer(offer));
    }

    [Fact]
    public void Validate_offer_should_reject_missing_product_target()
    {
        var offer = ValidOffer() with { Applicability = "Product", TargetProductId = null };
        Assert.Throws<DesktopApiException>(() => _validator.ValidateOffer(offer));
    }

    [Fact]
    public void Validate_offer_should_reject_missing_category_target()
    {
        var offer = ValidOffer() with { Applicability = "Category", TargetCategoryId = null };
        Assert.Throws<DesktopApiException>(() => _validator.ValidateOffer(offer));
    }

    [Fact]
    public void Validate_manual_operation_should_reject_zero_delta_and_empty_reason()
    {
        Assert.Throws<DesktopApiException>(() => _validator.ValidateManualOperation("+79990001122", 0m, "Причина"));
        Assert.Throws<DesktopApiException>(() => _validator.ValidateManualOperation("+79990001122", 1m, ""));
    }

    [Fact]
    public void Validate_report_period_should_reject_reversed_range()
    {
        Assert.Throws<DesktopApiException>(() => _validator.ValidateReportPeriod(DateTime.Today, DateTime.Today.AddDays(-1)));
    }

    [Fact]
    public void Validate_offer_should_accept_correct_global_percent_offer()
    {
        var offer = ValidOffer() with
        {
            DiscountType = "Percent",
            DiscountValue = 12.5m,
            BonusAccrualType = "Percent",
            BonusValue = 2.5m
        };

        _validator.ValidateOffer(offer);
    }

    private static PersonalOfferModel ValidOffer() => new(
        0,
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
