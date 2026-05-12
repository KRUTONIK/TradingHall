using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed class ReferenceDataApiClient : IReferenceDataApiClient
{
    private readonly HttpClient _client;
    public ReferenceDataApiClient(HttpClient client) => _client = client;

    public async Task<IReadOnlyCollection<ProductReferenceModel>> GetProductsAsync(string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync("api/desktop/reference/products", cancellationToken)).ReadOrThrowAsync<List<ProductReferenceModel>>();
    }

    public async Task<IReadOnlyCollection<CategoryReferenceModel>> GetCategoriesAsync(string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync("api/desktop/reference/categories", cancellationToken)).ReadOrThrowAsync<List<CategoryReferenceModel>>();
    }
}
