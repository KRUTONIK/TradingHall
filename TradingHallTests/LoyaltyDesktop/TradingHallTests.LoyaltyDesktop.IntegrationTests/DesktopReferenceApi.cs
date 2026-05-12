using LoyaltyDesktop.Core;
using System.Text;

namespace TradingHallTests.LoyaltyDesktopTests.IntegrationTests;

internal sealed class DesktopReferenceApi : IReferenceDataApiClient
{
    public Task<IReadOnlyCollection<ProductReferenceModel>> GetProductsAsync(string token, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<ProductReferenceModel>>(new[] { new ProductReferenceModel(1, "Молоко", 1, 95m), new ProductReferenceModel(2, "Сыр", 2, 320m) });

    public Task<IReadOnlyCollection<CategoryReferenceModel>> GetCategoriesAsync(string token, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyCollection<CategoryReferenceModel>>(new[] { new CategoryReferenceModel(1, "Молочная"), new CategoryReferenceModel(2, "Сыры") });
}
