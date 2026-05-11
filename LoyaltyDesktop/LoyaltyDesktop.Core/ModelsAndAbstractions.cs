using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core;

public sealed class DesktopClientOptions
{
    public string LoyaltyBaseUrl { get; set; } = "http://localhost:8082/";
    public string WorkstationCode { get; set; } = "WS-TEST-01";
    public string MachineName { get; set; } = Environment.MachineName;
    public string RabbitMqHost { get; set; } = "localhost";
    public string RabbitMqUsername { get; set; } = "guest";
    public string RabbitMqPassword { get; set; } = "guest";
    public string PurchaseInboxExchange { get; set; } = "erp.desktop.receipts";
    public string PurchaseInboxQueueName { get; set; } = string.Empty;
    public string PurchaseInboxRoutingKey { get; set; } = string.Empty;
    public string CalculationExchange { get; set; } = "desktop.cashdesk.calculations";
    public string CalculationRoutingKey { get; set; } = string.Empty;

    public string GetPurchaseInboxQueueName()
        => string.IsNullOrWhiteSpace(PurchaseInboxQueueName)
            ? $"desktop.receipts.{WorkstationCode}"
            : PurchaseInboxQueueName;

    public string GetPurchaseInboxRoutingKey()
        => string.IsNullOrWhiteSpace(PurchaseInboxRoutingKey)
            ? $"desktop.{WorkstationCode}"
            : PurchaseInboxRoutingKey;

    public string GetCalculationRoutingKey()
        => string.IsNullOrWhiteSpace(CalculationRoutingKey)
            ? $"cashdesk.{WorkstationCode}"
            : CalculationRoutingKey;
}

public sealed class DesktopApiException : Exception
{
    public DesktopApiException(string code, string message, int statusCode = 400) : base(message)
    {
        Code = code;
        StatusCode = statusCode;
    }

    public string Code { get; }
    public int StatusCode { get; }
}

public sealed record SessionToken(string AccessToken, DateTime ExpiresAt, string Role, string? Login = null)
{
    public string? ActorId { get; init; }
    public string? DisplayName { get; init; }
}

public sealed record CashierProfileModel(string Login, string Role, DateTime ExpiresAt, string? ActorId = null, string? DisplayName = null);
public sealed record CashierLoginResultModel(string AccessToken, DateTime ExpiresAt, string Role)
{
    public string? ActorId { get; init; }
    public string? DisplayName { get; init; }
}

public sealed record CustomerCardModel(int Id, string Phone, string Name, decimal BonusBalance);
public sealed record CustomerHistoryItemModel(Guid Id, int CustomerId, int? PurchaseId, string OperationType, decimal Amount, decimal BalanceBefore, decimal BalanceAfter, string Source, string Description, string? PerformedBy, string? PerformedRole, DateTime CreatedAt)
{
    public string OperationDisplay => OperationType switch
    {
        "Accrual" => "Начисление",
        "Redeem" => "Списание",
        "ManualAdjustment" => "Ручная корректировка",
        "ManualAccrual" => "Ручное начисление",
        "ManualRedeem" => "Ручное списание",
        "RedeemRollback" => "Возврат списания",
        "AccrualRollback" => "Отмена начисления",
        _ => OperationType
    };

    public string SourceDisplay => Source switch
    {
        "Purchase" => "Покупка",
        "Manual" => "Ручная операция",
        "ManualAdjustment" => "Ручная операция",
        "Rollback" => "Отмена покупки",
        _ => Source
    };

    public string WorkerDisplay => string.IsNullOrWhiteSpace(PerformedBy) ? "—" : $"№{PerformedBy}";
}

public sealed record OperationMessageModel(string Status, string? Target, int ExpiresInSeconds = 0);
public sealed record CouponModel(string CouponCode, string Description, DateTime ExpiresAt);
public sealed record TerminalInfoModel(string? CustomerName, string? CustomerPhone, decimal BonusBalance, string Message);
public sealed record PurchaseItemInput(int ProductId, decimal Quantity, decimal Price, int? CategoryId = null)
{
    public decimal Total => Quantity * Price;
}
public sealed record CalculatePurchaseRequestModel(string DeviceCode, string? CustomerPhone, decimal InitialAmount, string? CouponCode, decimal RequestedBonuses, string WorkstationCode, IReadOnlyCollection<PurchaseItemInput> Items);
public sealed record PurchaseLoyaltyResultModel(int ReceiptId, string Status, decimal FinalAmount, decimal SpentBonuses, decimal EarnedBonuses, decimal DiscountAmount, TerminalInfoModel? TerminalInfo, CouponModel? CouponPrint, IReadOnlyCollection<int> AppliedOfferIds);
public sealed record WorkflowOperationModel(
    int ReceiptId,
    string Status,
    string Message,
    CouponModel? CouponPrint = null,
    IReadOnlyCollection<CouponModel>? CouponPrints = null)
{
    public IReadOnlyCollection<CouponModel> CouponsToPrint
        => CouponPrints is { Count: > 0 }
            ? CouponPrints
            : CouponPrint is null
                ? Array.Empty<CouponModel>()
                : new[] { CouponPrint };
}
public sealed record EnsureWorkstationModel(string WorkstationCode, string QueueName, bool IsReady);
public sealed record PersonalOfferModel(int Id, string StatusType, string? Code, int? OwnerCustomerId, string Name, string? Description, DateTime StartDate, DateTime EndDate, string DiscountType, decimal DiscountValue, string BonusAccrualType, decimal BonusValue, string Applicability, int? TargetProductId, int? TargetCategoryId, decimal MinReceiptAmount)
{
    public string? OwnerCustomerPhone { get; init; }
    public string? TargetProductName { get; init; }
    public string? TargetCategoryName { get; init; }
    public string OfferTypeDisplay => string.IsNullOrWhiteSpace(Code) ? "Акция" : "Купон";
    public string StatusDisplay => StatusType switch
    {
        "Active" => "Активно",
        "Archived" => "Архив",
        _ => StatusType
    };
    public string DiscountDisplay => DiscountType switch
    {
        "Percent" => $"{DiscountValue:0.##}%",
        "Fixed" => $"{DiscountValue:0.##} руб.",
        _ => $"{DiscountValue:0.##}"
    };
    public string BonusDisplay => BonusAccrualType switch
    {
        "Percent" => $"{BonusValue:0.##}%",
        "Fixed" => $"{BonusValue:0.##}",
        _ => $"{BonusValue:0.##}"
    };
    public string ApplicabilityDisplay => Applicability switch
    {
        "AllReceipt" => "Весь чек",
        "Product" => TargetProductName ?? (TargetProductId.HasValue ? $"Товар №{TargetProductId.Value}" : "Товар"),
        "Category" => TargetCategoryName ?? (TargetCategoryId.HasValue ? $"Категория №{TargetCategoryId.Value}" : "Категория"),
        _ => Applicability
    };
}

public sealed record ProductReferenceModel(int Id, string Name, int CategoryId, decimal Price);
public sealed record CategoryReferenceModel(int Id, string Name);
public sealed record BuyerActivityReportRowModel(int Id, string Name, string Phone, decimal BonusBalance, int PurchasesCount, decimal EarnedBonuses, decimal SpentBonuses);
public sealed record PendingPurchaseModel(int ReceiptId, string DeviceCode, string WorkstationCode, decimal InitialAmount, IReadOnlyCollection<PurchaseItemInput> Items, DateTime ReceivedAtUtc);
public sealed record ReceiptStatusModel(int Id, string Status, string DeviceCode, decimal InitialAmount, decimal FinalAmount, decimal RequestedBonuses, string? CustomerPhoneSnapshot, string? TerminalInfoJson, string? CouponPrintJson);

public sealed class PendingPurchaseReceivedEventArgs : EventArgs
{
    public PendingPurchaseReceivedEventArgs(PendingPurchaseModel purchase) => Purchase = purchase;
    public PendingPurchaseModel Purchase { get; }
}

public sealed class InboxStatusChangedEventArgs : EventArgs
{
    public InboxStatusChangedEventArgs(string status, bool connected)
    {
        Status = status;
        Connected = connected;
    }

    public string Status { get; }
    public bool Connected { get; }
}

public interface IAuthApiClient
{
    Task<CashierLoginResultModel> LoginCashierAsync(string login, string password, CancellationToken cancellationToken);
}

public interface ICustomersApiClient
{
    Task<CustomerCardModel> RegisterAsync(string phone, string name, CancellationToken cancellationToken);
    Task<CustomerCardModel> GetByPhoneAsync(string phone, string token, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<CustomerHistoryItemModel>> GetHistoryAsync(string phone, string token, CancellationToken cancellationToken);
    Task<OperationMessageModel> RequestPhoneChangeAsync(string oldPhone, string name, string newPhone, string token, CancellationToken cancellationToken);
    Task<CustomerCardModel> ConfirmPhoneChangeAsync(string oldPhone, string name, string newPhone, string code, string token, CancellationToken cancellationToken);
    Task<TerminalInfoModel> GetTerminalInfoAsync(string phone, string token, CancellationToken cancellationToken);
    Task<CustomerCardModel> AdjustBalanceAsync(string phone, decimal delta, string reason, string token, CancellationToken cancellationToken);
}

public interface IOffersApiClient
{
    Task<IReadOnlyCollection<PersonalOfferModel>> GetActiveAsync(string phone, string token, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<PersonalOfferModel>> GetCatalogAsync(string token, CancellationToken cancellationToken);
    Task<PersonalOfferModel> CreateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken);
    Task<PersonalOfferModel> UpdateAsync(PersonalOfferModel offer, string token, CancellationToken cancellationToken);
    Task ArchiveAsync(int id, string token, CancellationToken cancellationToken);
}

public interface IReportsApiClient
{
    Task<IReadOnlyCollection<BuyerActivityReportRowModel>> GetBuyerActivityAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken);
    Task<string> ExportBuyerActivityCsvAsync(string token, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken);
}

public interface IReferenceDataApiClient
{
    Task<IReadOnlyCollection<ProductReferenceModel>> GetProductsAsync(string token, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<CategoryReferenceModel>> GetCategoriesAsync(string token, CancellationToken cancellationToken);
}

public interface ISalesApiClient
{
    Task<EnsureWorkstationModel> EnsureWorkstationAsync(string workstationCode, string machineName, string token, CancellationToken cancellationToken);
    Task<PurchaseLoyaltyResultModel> CalculateAsync(CalculatePurchaseRequestModel request, string token, CancellationToken cancellationToken);
    Task<WorkflowOperationModel> ConfirmAsync(int receiptId, string workstationCode, string token, CancellationToken cancellationToken);
    Task<WorkflowOperationModel> RollbackAsync(int receiptId, string workstationCode, string reason, string token, CancellationToken cancellationToken);
    Task<ReceiptStatusModel> GetReceiptAsync(int receiptId, string token, CancellationToken cancellationToken);
}

public interface IReceiptPrinterAdapter
{
    Task PrintCouponAsync(CouponModel coupon, CancellationToken cancellationToken);

    async Task PrintCouponsAsync(IReadOnlyCollection<CouponModel> coupons, CancellationToken cancellationToken)
    {
        foreach (var coupon in coupons)
        {
            await PrintCouponAsync(coupon, cancellationToken);
        }
    }
}

public interface ITerminalDisplayAdapter
{
    void ShowCustomerSummary(string text);
    void ShowPurchasePreview(string text);
    void ShowSuccessMessage(string text);
    void Clear();
}

public interface ITokenStore
{
    Task SaveAsync(SessionToken token, CancellationToken cancellationToken);
    Task<SessionToken?> LoadAsync(CancellationToken cancellationToken);
    Task ClearAsync(CancellationToken cancellationToken);
}

public interface IPurchaseInboxFeed : IDisposable, IAsyncDisposable
{
    event EventHandler<PendingPurchaseReceivedEventArgs>? PurchaseReceived;
    event EventHandler<InboxStatusChangedEventArgs>? StatusChanged;
    Task StartAsync(CancellationToken cancellationToken);
    Task StopAsync(CancellationToken cancellationToken);
}

public static class HttpClientExtensions
{
    public static void SetBearer(this HttpClient client, string token)
        => client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

    public static async Task<T> ReadOrThrowAsync<T>(this HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            var value = await response.Content.ReadFromJsonAsync<T>(new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                PropertyNameCaseInsensitive = true
            });
            return value ?? throw new DesktopApiException("invalid_payload", "Пустой ответ сервера.", (int)response.StatusCode);
        }

        var raw = await response.Content.ReadAsStringAsync();
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var code = doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() ?? "http_error" : "http_error";
            var message = doc.RootElement.TryGetProperty("message", out var m) ? m.GetString() ?? raw : raw;
            throw new DesktopApiException(code, message, (int)response.StatusCode);
        }
        catch (JsonException)
        {
            throw new DesktopApiException("http_error", raw, (int)response.StatusCode);
        }
    }
}
