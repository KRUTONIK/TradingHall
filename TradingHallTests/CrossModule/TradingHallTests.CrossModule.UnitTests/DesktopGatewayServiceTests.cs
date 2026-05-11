using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Models;
using LoyaltyServer.Application.Services;
using Xunit;

namespace TradingHallTests.CrossModule.UnitTests;

public sealed class DesktopGatewayServiceTests
{
    [Fact]
    public async Task Reference_requests_should_be_forwarded_to_erp_with_cashier_token()
    {
        var erp = new FakeTradingHallERP();
        erp.Products.Add(new ProductReferenceDto(1, "Молоко", 2, 95m));
        erp.Categories.Add(new CategoryReferenceDto(2, "Молочные продукты"));
        var service = new DesktopGatewayService(erp);

        var products = await service.GetProductsAsync("cashier-token", CancellationToken.None);
        var categories = await service.GetCategoriesAsync("cashier-token", CancellationToken.None);

        Assert.Single(products);
        Assert.Single(categories);
        Assert.Equal("Молоко", products.Single().Name);
        Assert.Equal("Молочные продукты", categories.Single().Name);
        Assert.Equal(new[] { "cashier-token", "cashier-token" }, erp.ForwardedTokens);
    }

    [Fact]
    public async Task Sales_requests_should_be_forwarded_to_erp_through_loyalty_server()
    {
        var erp = new FakeTradingHallERP();
        var service = new DesktopGatewayService(erp);

        var result = await service.CalculateAsync(
            new DesktopCalculateReceiptRequest(
                "POS-1",
                "+79990001122",
                190m,
                null,
                0m,
                "WS-01",
                new[] { new SaleItemDto(1, 2m, 95m, 2) }),
            "manager-token",
            CancellationToken.None);

        Assert.Equal(100, result.ReceiptId);
        Assert.Equal("Calculated", result.Status);
        Assert.Equal("manager-token", erp.ForwardedTokens.Single());
    }

    [Fact]
    public async Task Sales_gateway_should_reject_empty_token_before_erp_call()
    {
        var erp = new FakeTradingHallERP();
        var service = new DesktopGatewayService(erp);

        await Assert.ThrowsAsync<UnauthorizedExceptionEx>(() => service.CalculateAsync(
            new DesktopCalculateReceiptRequest(
                "POS-1",
                "+79990001122",
                95m,
                null,
                0m,
                "WS-01",
                new[] { new SaleItemDto(1, 1m, 95m, 2) }),
            " ",
            CancellationToken.None));

        Assert.Empty(erp.ForwardedTokens);
    }

    [Fact]
    public async Task Get_receipt_should_translate_missing_erp_receipt_to_not_found()
    {
        var erp = new FakeTradingHallERP { ReceiptResponse = null };
        var service = new DesktopGatewayService(erp);

        await Assert.ThrowsAsync<NotFoundException>(() => service.GetReceiptAsync(404, "cashier-token", CancellationToken.None));
    }
}
