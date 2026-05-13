using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CashDeskServer.Api.Models.Auth;
using CashDeskServer.Api.Models.Cash;
using CashDeskServer.Api.Models.Workstation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CashDeskServer.Api.Clients;

public sealed class ErpClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly IReadOnlyDictionary<string, int> DemoBarcodeMap = new Dictionary<string, int>
    {
        ["4600000000010"] = 1,
        ["4600000000027"] = 2,
        ["4600000000034"] = 3,
        ["4600000000041"] = 4
    };

    private readonly HttpClient _httpClient;
    private readonly ILogger<ErpClient> _logger;

    public ErpClient(HttpClient httpClient, ILogger<ErpClient>? logger = null)
    {
        _httpClient = httpClient;
        _logger = logger ?? NullLogger<ErpClient>.Instance;
    }

    public async Task<CashierLoginResponse> LoginCashierAsync(
        LoginCashierRequest payload,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/cashier-login")
        {
            Content = JsonContent.Create(payload, options: JsonOptions)
        };

        using var response = await SendAsync(request, "Не получилось получить ответ от ERP", cancellationToken);
        return await ReadResponseAsync<CashierLoginResponse>(
            response,
            "Не получилось получить ответ от ERP",
            cancellationToken);
    }

    public async Task<EnsureWorkstationResponse> EnsureWorkstationAsync(
        EnsureWorkstationRequest payload,
        string token,
        CancellationToken cancellationToken)
    {
        using var request = CreatePostRequest("/api/workstations/ensure", payload, token);
        using var response = await SendAsync(request, "Не получилось получить ответ от ERP", cancellationToken);
        return await ReadResponseAsync<EnsureWorkstationResponse>(response, "Не получилось получить ответ от ERP", cancellationToken);
    }

    public async Task<CalculateReceiptResult> CalculateAsync(
        ErpCalculateReceiptRequest payload,
        string token,
        CancellationToken cancellationToken)
    {
        using var request = CreatePostRequest("/api/sales/calculate", payload, token);
        using var response = await SendAsync(request, "Не получилось получить ответ от ERP", cancellationToken);
        return await ReadResponseAsync<CalculateReceiptResult>(response, "Не получилось получить ответ от ERP", cancellationToken);
    }

    public async Task<CalculateReceiptResult> SubmitReceiptForLoyaltyAsync(
        ErpSubmitReceiptRequest payload,
        string token,
        CancellationToken cancellationToken)
    {
        using var request = CreatePostRequest("/api/sales/cashdesk/submit", payload, token);
        using var response = await SendAsync(request, "Не удалось отправить чек в ERP", cancellationToken);
        return await ReadResponseAsync<CalculateReceiptResult>(response, "Не удалось отправить чек в ERP", cancellationToken);
    }

    public async Task<ErpProductDto?> GetProductByIdAsync(
        int productId,
        string token,
        CancellationToken cancellationToken)
    {
        var products = await GetProductsAsync(token, cancellationToken);
        return products.FirstOrDefault(x => x.Id == productId);
    }

    public async Task<ErpReceiptStatusDto?> GetReceiptStatusAsync(
        int receiptId,
        string token,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/sales/{receiptId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await SendAsync(request, "Не удалось получить обновлённый чек из ERP", cancellationToken);
        if ((int)response.StatusCode == StatusCodes.Status404NotFound)
        {
            return null;
        }

        return await ReadResponseAsync<ErpReceiptStatusDto>(
            response,
            "Не удалось получить обновлённый чек из ERP",
            cancellationToken);
    }

    public async Task<ErpProductDto?> GetProductByBarcodeAsync(
        string barcode,
        string token,
        CancellationToken cancellationToken)
    {
        var products = await GetProductsAsync(token, cancellationToken);
        var product = products.FirstOrDefault(x =>
            string.Equals(x.Barcode, barcode, StringComparison.OrdinalIgnoreCase));

        if (product is not null)
        {
            return product;
        }

        // В текущей демо-ERP у товара пока нет поля barcode.
        // Когда ERP начнёт отдавать штрихкод, этот временный маппинг можно удалить.
        if (!DemoBarcodeMap.TryGetValue(barcode, out var productId))
        {
            return null;
        }

        product = products.FirstOrDefault(x => x.Id == productId);
        return product is null
            ? null
            : product with { Barcode = barcode };
    }

    public async Task<WorkflowResult> ConfirmAsync(
        ErpReceiptWorkflowRequest payload,
        string token,
        CancellationToken cancellationToken)
    {
        using var request = CreatePostRequest("/api/sales/confirm", payload, token);
        using var response = await SendAsync(request, "Не получилось получить ответ от ERP", cancellationToken);
        return await ReadResponseAsync<WorkflowResult>(response, "Не получилось получить ответ от ERP", cancellationToken);
    }

    public async Task<WorkflowResult> RollbackAsync(
        ErpRollbackReceiptRequest payload,
        string token,
        CancellationToken cancellationToken)
    {
        using var request = CreatePostRequest("/api/sales/rollback", payload, token);
        using var response = await SendAsync(request, "Не получилось получить ответ от ERP", cancellationToken);
        return await ReadResponseAsync<WorkflowResult>(response, "Не получилось получить ответ от ERP", cancellationToken);
    }

    public async Task<ValidateGiftCertificateResponse> ValidateGiftCertificateAsync(
        ValidateGiftCertificateRequest payload,
        string token,
        CancellationToken cancellationToken)
    {
        using var request = CreatePostRequest("/api/gift-certificates/validate", payload, token);
        using var response = await SendAsync(request, "Не удалось проверить сертификат в ERP", cancellationToken);
        return await ReadResponseAsync<ValidateGiftCertificateResponse>(
            response,
            "Не удалось проверить сертификат в ERP",
            cancellationToken);
    }

    public async Task<bool> PingAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _httpClient.GetAsync("/health/live", cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private async Task<IReadOnlyCollection<ErpProductDto>> GetProductsAsync(
        string token,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/products");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await SendAsync(request, "Не получилось получить товар из ERP", cancellationToken);
        var products = await ReadResponseAsync<IReadOnlyCollection<ErpProductDto>>(
            response,
            "Не получилось получить товар из ERP",
            cancellationToken);

        return products;
    }

    private static HttpRequestMessage CreatePostRequest<T>(string url, T payload, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(payload, options: JsonOptions)
        };

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        string fallbackMessage,
        CancellationToken cancellationToken)
    {
        try
        {
            var method = request.Method.Method;
            var url = request.RequestUri?.ToString() ?? string.Empty;
            _logger.LogInformation(
                "ERP request: {Method} {BaseUrl}{Url}",
                method,
                _httpClient.BaseAddress?.ToString().TrimEnd('/') ?? string.Empty,
                url);

            var response = await _httpClient.SendAsync(request, cancellationToken);
            _logger.LogInformation(
                "ERP response: {StatusCode} for {Method} {BaseUrl}{Url}",
                (int)response.StatusCode,
                method,
                _httpClient.BaseAddress?.ToString().TrimEnd('/') ?? string.Empty,
                url);
            return response;
        }
        catch (HttpRequestException ex)
        {
            throw new ExternalApiException(fallbackMessage, StatusCodes.Status502BadGateway, ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ExternalApiException(fallbackMessage, StatusCodes.Status504GatewayTimeout, ex);
        }
    }

    private async Task<T> ReadResponseAsync<T>(
        HttpResponseMessage response,
        string fallbackMessage,
        CancellationToken cancellationToken)
    {
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var error = ExtractErrorMessage(content);
            var details = ExtractErrorDetails(content);
            _logger.LogWarning(
                "ERP вернула ошибку: statusCode={StatusCode}, error={Error}, details={Details}, body={Body}",
                (int)response.StatusCode,
                error ?? "-",
                details ?? "-",
                content);

            throw new ExternalApiException(
                error ?? details ?? fallbackMessage,
                (int)response.StatusCode,
                details: details);
        }

        var result = JsonSerializer.Deserialize<T>(content, JsonOptions);
        return result ?? throw new ExternalApiException(fallbackMessage, StatusCodes.Status502BadGateway);
    }

    private static string? ExtractErrorMessage(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(content);
            var root = document.RootElement;

            if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String)
            {
                return error.GetString();
            }

            if (root.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
            {
                return message.GetString();
            }

            if (root.TryGetProperty("details", out var details) && details.ValueKind == JsonValueKind.String)
            {
                return details.GetString();
            }

            if (root.TryGetProperty("lastError", out var lastError) && lastError.ValueKind == JsonValueKind.String)
            {
                return lastError.GetString();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private static string? ExtractErrorDetails(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(content);
            var root = document.RootElement;

            if (root.TryGetProperty("details", out var details))
            {
                if (details.ValueKind == JsonValueKind.String)
                {
                    return details.GetString();
                }

                if (details.ValueKind == JsonValueKind.Object
                    && details.TryGetProperty("lastError", out var nestedLastError)
                    && nestedLastError.ValueKind == JsonValueKind.String)
                {
                    return nestedLastError.GetString();
                }

                return details.ToString();
            }

            if (root.TryGetProperty("lastError", out var lastError) && lastError.ValueKind == JsonValueKind.String)
            {
                return lastError.GetString();
            }

            if (root.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
            {
                return message.GetString();
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}
