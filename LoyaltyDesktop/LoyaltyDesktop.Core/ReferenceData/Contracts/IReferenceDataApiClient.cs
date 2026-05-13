
namespace LoyaltyDesktop.Core.ReferenceData.Contracts;

public interface IReferenceDataApiClient
{
    Task<IReadOnlyCollection<ProductReferenceModel>> GetProductsAsync(string token, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<CategoryReferenceModel>> GetCategoriesAsync(string token, CancellationToken cancellationToken);
}
