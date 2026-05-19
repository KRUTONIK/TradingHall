using Xunit;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class InputValidatorTests
{
    [Fact]
    public void ValidateCustomerRegistration_should_fail_when_phone_missing()
    {
        var validator = new InputValidator();
        Assert.Throws<DesktopApiException>(() => validator.ValidateCustomerRegistration("", "Иван"));
    }

    [Theory]
    [InlineData("+7")]
    [InlineData("79990001122")]
    [InlineData("+7999000112")]
    [InlineData("+799900011223")]
    [InlineData(" +79990001122")]
    public void ValidatePhone_should_accept_only_program_phone_format(string phone)
    {
        var validator = new InputValidator();
        Assert.Throws<DesktopApiException>(() => validator.ValidatePhone(phone));
    }

    [Fact]
    public void ValidatePhone_should_accept_expected_format()
    {
        var validator = new InputValidator();
        validator.ValidatePhone("+79990001122");
    }

    [Fact]
    public void ValidateCustomerRecovery_should_fail_when_new_phone_missing()
    {
        var validator = new InputValidator();
        Assert.Throws<DesktopApiException>(() => validator.ValidateCustomerRecovery("+79990001122", "Иван", ""));
    }

    [Fact]
    public void ValidateLoyaltyCalculation_should_fail_when_items_empty()
    {
        var validator = new InputValidator();
        Assert.Throws<DesktopApiException>(() => validator.ValidateLoyaltyCalculation("POS-01", 100m, 0m, Array.Empty<PurchaseItemInput>()));
    }

    [Fact]
    public void ValidateLoyaltyCalculation_should_fail_when_optional_customer_phone_has_wrong_format()
    {
        var validator = new InputValidator();
        var items = new[] { new PurchaseItemInput(1, 1m, 100m, 2) };
        Assert.Throws<DesktopApiException>(() => validator.ValidateLoyaltyCalculation("POS-01", 100m, 0m, items, "+7999000112"));
    }

    [Fact]
    public void ValidateHistoryPeriod_should_fail_when_end_is_not_later_than_start()
    {
        var validator = new InputValidator();
        var date = new DateTime(2026, 5, 17, 0, 0, 0, DateTimeKind.Utc);
        Assert.Throws<DesktopApiException>(() => validator.ValidateHistoryPeriod(date, date));
    }


    [Fact]
    public void ValidateLoyaltyCalculation_should_fail_when_bonus_redeem_covers_whole_receipt()
    {
        var validator = new InputValidator();
        var items = new[] { new PurchaseItemInput(1, 1m, 100m, 2) };

        var ex = Assert.Throws<DesktopApiException>(() => validator.ValidateLoyaltyCalculation("POS-01", 100m, 100m, items));

        Assert.Contains("минимум 1 рубль", ex.Message);
    }

    [Fact]
    public void ValidateLoyaltyCalculation_should_accept_bonus_redeem_when_one_ruble_left()
    {
        var validator = new InputValidator();
        var items = new[] { new PurchaseItemInput(1, 1m, 100m, 2) };

        validator.ValidateLoyaltyCalculation("POS-01", 100m, 99m, items);
    }

    [Fact]
    public void ValidateOffer_should_reject_missing_description()
    {
        var validator = new InputValidator();
        var offer = ValidOffer() with { Description = "   " };

        var ex = Assert.Throws<DesktopApiException>(() => validator.ValidateOffer(offer));

        Assert.Contains("Описание", ex.Message);
    }

    [Fact]
    public void ValidateOffer_should_reject_one_hundred_percent_discount()
    {
        var validator = new InputValidator();
        var offer = ValidOffer(discountType: "Percent", discountValue: 100m);

        var ex = Assert.Throws<DesktopApiException>(() => validator.ValidateOffer(offer));

        Assert.Contains("100% запрещена", ex.Message);
    }

    [Fact]
    public void ValidateOffer_should_reject_fixed_discount_without_minimum_payment_gap()
    {
        var validator = new InputValidator();
        var offer = ValidOffer(discountType: "Fixed", discountValue: 100m, minReceiptAmount: 100m);

        var ex = Assert.Throws<DesktopApiException>(() => validator.ValidateOffer(offer));

        Assert.Contains("минимум на 1 рубль", ex.Message);
    }

    [Fact]
    public void ValidateOffer_should_accept_fixed_discount_with_minimum_payment_gap()
    {
        var validator = new InputValidator();
        var offer = ValidOffer(discountType: "Fixed", discountValue: 100m, minReceiptAmount: 101m);

        validator.ValidateOffer(offer);
    }

    [Fact]
    public void ValidateOffer_should_accept_discount_less_than_one_hundred_percent()
    {
        var validator = new InputValidator();
        var offer = ValidOffer(discountType: "Percent", discountValue: 99.99m, minReceiptAmount: 0m);

        validator.ValidateOffer(offer);
    }

    [Theory]
    [InlineData("ABC")]
    [InlineData("_ABC")]
    [InlineData("ПРОМО10")]
    [InlineData("BAD CODE")]
    public void ValidateOffer_should_reject_invalid_coupon_code(string code)
    {
        var validator = new InputValidator();
        var offer = ValidOffer(code: code, ownerPhone: "+79990001122");

        var ex = Assert.Throws<DesktopApiException>(() => validator.ValidateOffer(offer));

        Assert.Contains("Промокод должен содержать", ex.Message);
    }

    [Fact]
    public void ValidateOffer_should_accept_valid_coupon_code()
    {
        var validator = new InputValidator();
        var offer = ValidOffer(code: "WELCOME_10", ownerPhone: "+79990001122");

        validator.ValidateOffer(offer);
    }

    private static PersonalOfferModel ValidOffer(
        string? code = null,
        string? ownerPhone = null,
        string discountType = "Fixed",
        decimal discountValue = 10m,
        decimal minReceiptAmount = 11m)
        => new(
            0,
            "Active",
            code,
            null,
            "Тестовая акция",
            "Описание",
            DateTime.UtcNow.AddDays(-1),
            DateTime.UtcNow.AddDays(5),
            discountType,
            discountValue,
            "Fixed",
            0m,
            "AllReceipt",
            null,
            null,
            minReceiptAmount)
        {
            OwnerCustomerPhone = ownerPhone
        };

}
