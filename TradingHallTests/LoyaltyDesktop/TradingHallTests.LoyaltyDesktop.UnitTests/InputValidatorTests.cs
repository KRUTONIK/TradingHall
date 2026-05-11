using Xunit;
using LoyaltyDesktop.Core;

namespace TradingHallTests.LoyaltyDesktopTests.UnitTests;

public sealed class InputValidatorTests
{
    [Fact]
    public void ValidateCustomerRegistration_should_fail_when_phone_missing()
    {
        var validator = new InputValidator();
        Assert.Throws<DesktopApiException>(() => validator.ValidateCustomerRegistration("", "Иван"));
    }

    [Fact]
    public void ValidateCustomerRecovery_should_fail_when_new_phone_missing()
    {
        var validator = new InputValidator();
        Assert.Throws<DesktopApiException>(() => validator.ValidateCustomerRecovery("+7", "Иван", ""));
    }

    [Fact]
    public void ValidateLoyaltyCalculation_should_fail_when_items_empty()
    {
        var validator = new InputValidator();
        Assert.Throws<DesktopApiException>(() => validator.ValidateLoyaltyCalculation("POS-01", 100m, 0m, Array.Empty<PurchaseItemInput>()));
    }
}
