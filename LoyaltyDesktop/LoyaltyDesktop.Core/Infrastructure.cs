using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed class AuthApiClient : IAuthApiClient
{
    private readonly HttpClient _httpClient;
    public AuthApiClient(HttpClient httpClient) => _httpClient = httpClient;

    public async Task<CashierLoginResultModel> LoginCashierAsync(string login, string password, CancellationToken cancellationToken)
        => await (await _httpClient.PostAsJsonAsync("api/auth/cashiers/login", new { login, password }, cancellationToken)).ReadOrThrowAsync<CashierLoginResultModel>();
}

public sealed class CustomersApiClient : ICustomersApiClient
{
    private readonly HttpClient _client;
    public CustomersApiClient(HttpClient client) => _client = client;

    public async Task<CustomerCardModel> RegisterAsync(string phone, string name, CancellationToken cancellationToken)
        => await (await _client.PostAsJsonAsync("api/customers/register", new { phone, name }, cancellationToken)).ReadOrThrowAsync<CustomerCardModel>();

    public async Task<CustomerCardModel> GetByPhoneAsync(string phone, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync($"api/customers/by-phone/{Uri.EscapeDataString(phone)}", cancellationToken)).ReadOrThrowAsync<CustomerCardModel>();
    }

    public async Task<IReadOnlyCollection<CustomerHistoryItemModel>> GetHistoryAsync(string phone, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync($"api/customers/{Uri.EscapeDataString(phone)}/history", cancellationToken)).ReadOrThrowAsync<List<CustomerHistoryItemModel>>();
    }

    public async Task<OperationMessageModel> RequestPhoneChangeAsync(string oldPhone, string name, string newPhone, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/customers/change-phone/request", new { oldPhone, name, newPhone }, cancellationToken)).ReadOrThrowAsync<OperationMessageModel>();
    }

    public async Task<CustomerCardModel> ConfirmPhoneChangeAsync(string oldPhone, string name, string newPhone, string code, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/customers/change-phone/confirm", new { oldPhone, name, newPhone, code }, cancellationToken)).ReadOrThrowAsync<CustomerCardModel>();
    }

    public async Task<TerminalInfoModel> GetTerminalInfoAsync(string phone, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync($"api/terminal/{Uri.EscapeDataString(phone)}", cancellationToken)).ReadOrThrowAsync<TerminalInfoModel>();
    }

    public async Task<CustomerCardModel> AdjustBalanceAsync(string phone, decimal delta, string reason, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/customers/adjust-balance", new { phone, delta, reason }, cancellationToken)).ReadOrThrowAsync<CustomerCardModel>();
    }
}

public sealed class OffersApiClient : IOffersApiClient
{
    private readonly HttpClient _client;
    public OffersApiClient(HttpClient client) => _client = client;

    public async Task<IReadOnlyCollection<PersonalOfferModel>> GetActiveAsync(string phone, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync($"api/offers/active/{Uri.EscapeDataString(phone)}", cancellationToken)).ReadOrThrowAsync<List<PersonalOfferModel>>();
    }

    public async Task<IReadOnlyCollection<PersonalOfferModel>> GetCatalogAsync(string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync("api/offers/catalog", cancellationToken)).ReadOrThrowAsync<List<PersonalOfferModel>>();
    }

    public async Task<PersonalOfferModel> CreateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/offers", Payload(offer), cancellationToken)).ReadOrThrowAsync<PersonalOfferModel>();
    }

    public async Task<PersonalOfferModel> UpdateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PutAsJsonAsync($"api/offers/{offer.Id}", Payload(offer), cancellationToken)).ReadOrThrowAsync<PersonalOfferModel>();
    }

    public async Task ArchiveAsync(int id, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        _ = await (await _client.DeleteAsync($"api/offers/{id}", cancellationToken)).ReadOrThrowAsync<Dictionary<string, object>>();
    }

    private static object Payload(PersonalOfferModel offer)
        => new
        {
            statusType = offer.StatusType,
            code = offer.Code,
            ownerCustomerId = offer.OwnerCustomerId,
            ownerCustomerPhone = offer.OwnerCustomerPhone,
            name = offer.Name,
            description = offer.Description,
            startDate = offer.StartDate,
            endDate = offer.EndDate,
            discountType = offer.DiscountType,
            discountValue = offer.DiscountValue,
            bonusAccrualType = offer.BonusAccrualType,
            bonusValue = offer.BonusValue,
            applicability = offer.Applicability,
            targetProductId = offer.TargetProductId,
            targetCategoryId = offer.TargetCategoryId,
            minReceiptAmount = offer.MinReceiptAmount
        };
}

public sealed class ReportsApiClient : IReportsApiClient
{
    private readonly HttpClient _client;
    public ReportsApiClient(HttpClient client) => _client = client;

    public async Task<IReadOnlyCollection<BuyerActivityReportRowModel>> GetBuyerActivityAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync(BuildReportUrl("api/reports/customer-activity", fromUtc, toUtc), cancellationToken)).ReadOrThrowAsync<List<BuyerActivityReportRowModel>>();
    }

    public async Task<string> ExportBuyerActivityCsvAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        var response = await _client.GetAsync(BuildReportUrl("api/reports/customer-activity/export", fromUtc, toUtc), cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _ = await response.ReadOrThrowAsync<Dictionary<string, object>>();
        }
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    private static string BuildReportUrl(string path, DateTime? fromUtc, DateTime? toUtc)
    {
        var query = new List<string>();
        if (fromUtc.HasValue) query.Add($"from={Uri.EscapeDataString(fromUtc.Value.ToString("O"))}");
        if (toUtc.HasValue) query.Add($"to={Uri.EscapeDataString(toUtc.Value.ToString("O"))}");
        return query.Count == 0 ? path : $"{path}?{string.Join("&", query)}";
    }
}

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

public sealed class SalesApiClient : ISalesApiClient
{
    private readonly HttpClient _client;
    public SalesApiClient(HttpClient client) => _client = client;

    public async Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, string machineName, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/desktop/workstations/ensure", new { workstationCode, machineName, clientType = "loyalty-module" }, cancellationToken)).ReadOrThrowAsync<EnsureWorkstationModel>();
    }

    public async Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/desktop/sales/calculate", new
        {
            deviceCode = request.DeviceCode,
            customerPhone = request.CustomerPhone,
            initialAmount = request.InitialAmount,
            couponCode = request.CouponCode,
            requestedBonuses = request.RequestedBonuses,
            workstationCode = request.WorkstationCode,
            items = request.Items.Select(x => new { productId = x.ProductId, quantity = x.Quantity, price = x.Price, categoryId = x.CategoryId }).ToArray()
        }, cancellationToken)).ReadOrThrowAsync<PurchaseLoyaltyResultModel>();
    }

    public async Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/desktop/sales/confirm", new { receiptId, workstationCode }, cancellationToken)).ReadOrThrowAsync<WorkflowOperationModel>();
    }

    public async Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.PostAsJsonAsync("api/desktop/sales/rollback", new { receiptId, workstationCode, reason }, cancellationToken)).ReadOrThrowAsync<WorkflowOperationModel>();
    }

    public async Task<ReceiptStatusModel> GetReceiptAsync(int receiptId, string token, CancellationToken cancellationToken)
    {
        _client.SetBearer(token);
        return await (await _client.GetAsync($"api/desktop/sales/receipts/{receiptId}", cancellationToken)).ReadOrThrowAsync<ReceiptStatusModel>();
    }
}

public sealed class FileTokenStore : ITokenStore
{
    private readonly string _path;

    public FileTokenStore(string? path = null)
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TradingHallLoyaltyDesktop");
        Directory.CreateDirectory(folder);
        _path = path ?? Path.Combine(folder, "session.json");
    }

    public async Task SaveAsync(SessionToken token, CancellationToken cancellationToken)
        => await File.WriteAllTextAsync(_path, JsonSerializer.Serialize(token), cancellationToken);

    public async Task<SessionToken?> LoadAsync(CancellationToken cancellationToken)
        => File.Exists(_path) ? JsonSerializer.Deserialize<SessionToken>(await File.ReadAllTextAsync(_path, cancellationToken)) : null;

    public Task ClearAsync(CancellationToken cancellationToken)
    {
        if (File.Exists(_path))
            File.Delete(_path);
        return Task.CompletedTask;
    }
}
