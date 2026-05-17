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
}
