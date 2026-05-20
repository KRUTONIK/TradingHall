using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using LoyaltyServer.Application.Abstractions;
using LoyaltyServer.Application.Common.Exceptions;
using LoyaltyServer.Application.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace LoyaltyServer.Infrastructure.Http;

public sealed class TradingHallErpClient : ITradingHallErpClient
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public TradingHallErpClient(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _configuration = configuration;
    }

    public async Task<CashierMirrorDto> CashierLoginAsync(string login, string password, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/internal/auth/cashier-login")
        {
            Content = JsonContent.Create(new CashierLoginRequest(login, password), options: JsonOptions)
        };

        request.Headers.Add("X-Internal-Key", _configuration["Erp:InternalSharedKey"]);

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        return await ReadOrThrowAsync<CashierMirrorDto>(response, "erp_login_failed", "Не удалось выполнить вход кассира через ERP.", cancellationToken);
    }

    public async Task<EnsureWorkstationResponse> AttachWorkstationAsync(string workstationCode, string machineName, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/workstations/attach-loyalty")
        {
            Content = JsonContent.Create(new
            {
                workstationCode,
                machineName,
                clientType = "loyalty-module"
            }, options: JsonOptions)
        };

        request.Headers.Add("X-Internal-Key", _configuration["Erp:InternalSharedKey"]);

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        return await ReadOrThrowAsync<EnsureWorkstationResponse>(response, "erp_attach_failed", "Не удалось привязать desktop-модуль лояльности к очереди ERP.", cancellationToken);
    }

    public async Task<IReadOnlyCollection<ProductReferenceDto>> GetProductsAsync(string accessToken, CancellationToken cancellationToken)
        => await SendToErpAsync<List<ProductReferenceDto>>(HttpMethod.Get, "/api/products", accessToken, null, cancellationToken);

    public async Task<IReadOnlyCollection<CategoryReferenceDto>> GetCategoriesAsync(string accessToken, CancellationToken cancellationToken)
        => await SendToErpAsync<List<CategoryReferenceDto>>(HttpMethod.Get, "/api/categories", accessToken, null, cancellationToken);

    public async Task<EnsureWorkstationResponse> EnsureWorkstationAsync(EnsureWorkstationRequest request, string accessToken, CancellationToken cancellationToken)
        => await SendToErpAsync<EnsureWorkstationResponse>(HttpMethod.Post, "/api/workstations/ensure", accessToken, request, cancellationToken);

    public async Task<CalculateReceiptResult> CalculateReceiptAsync(DesktopCalculateReceiptRequest request, string accessToken, CancellationToken cancellationToken)
        => await SendToErpAsync<CalculateReceiptResult>(HttpMethod.Post, "/api/sales/calculate", accessToken, request, cancellationToken);

    public async Task<WorkflowResult> ConfirmReceiptAsync(DesktopConfirmReceiptRequest request, string accessToken, CancellationToken cancellationToken)
        => await SendToErpAsync<WorkflowResult>(HttpMethod.Post, "/api/sales/confirm", accessToken, request, cancellationToken);

    public async Task<WorkflowResult> RollbackReceiptAsync(DesktopRollbackReceiptRequest request, string accessToken, CancellationToken cancellationToken)
        => await SendToErpAsync<WorkflowResult>(HttpMethod.Post, "/api/sales/rollback", accessToken, request, cancellationToken);

    public async Task<ReceiptStatusDto?> GetReceiptAsync(int receiptId, string accessToken, CancellationToken cancellationToken)
        => await SendToErpAsync<ReceiptStatusDto?>(HttpMethod.Get, $"/api/sales/{receiptId}", accessToken, null, cancellationToken);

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

    private async Task<T> SendToErpAsync<T>(HttpMethod method, string path, string accessToken, object? payload, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ResolveAccessToken(accessToken));
        if (payload is not null)
        {
            request.Content = JsonContent.Create(payload, options: JsonOptions);
        }

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        return await ReadOrThrowAsync<T>(response, "erp_request_failed", "ERP вернула ошибку при обработке запроса.", cancellationToken);
    }

    private string ResolveAccessToken(string accessToken)
    {
        if (!string.IsNullOrWhiteSpace(accessToken))
        {
            return accessToken.Trim();
        }

        var signingKey = _configuration["Jwt:SigningKey"]
            ?? throw new AppException("erp_service_token_not_configured", "Не настроен ключ JWT для внутреннего обращения к ERP.", 500);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var now = DateTime.UtcNow;
        var claims = new[]
        {
            new Claim("cashier_id", "0"),
            new Claim("login", "loyalty-service"),
            new Claim("name", "Loyalty Server"),
            new Claim("role", "Manager"),
            new Claim(ClaimTypes.Role, "Manager")
        };

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            notBefore: now,
            expires: now.AddMinutes(5),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static async Task<T> ReadOrThrowAsync<T>(HttpResponseMessage response, string defaultCode, string defaultMessage, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            var value = await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken);
            return value ?? throw new AppException("erp_empty_response", "ERP вернула пустой ответ.", (int)response.StatusCode);
        }

        var raw = await response.Content.ReadAsStringAsync(cancellationToken);
        var (code, message) = ParseErpError(raw, defaultCode, defaultMessage);
        throw new AppException(code, message, (int)response.StatusCode);
    }

    private static (string Code, string Message) ParseErpError(string raw, string defaultCode, string defaultMessage)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return (defaultCode, defaultMessage);
        }

        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;

            var code = root.TryGetProperty("code", out var codeEl)
                ? codeEl.GetString() ?? defaultCode
                : defaultCode;

            var message = root.TryGetProperty("message", out var messageEl)
                ? messageEl.GetString() ?? defaultMessage
                : root.TryGetProperty("error", out var errorEl)
                    ? errorEl.GetString() ?? defaultMessage
                    : defaultMessage;

            var details = ExtractDetails(root);
            if (!string.IsNullOrWhiteSpace(details) && !string.Equals(details, message, StringComparison.OrdinalIgnoreCase))
            {
                message = $"{message}: {details}";
            }

            return (code, message);
        }
        catch (JsonException)
        {
            return (defaultCode, raw);
        }
    }
    private static string? ExtractDetails(JsonElement root)
    {
        if (root.TryGetProperty("lastError", out var lastError) && lastError.ValueKind == JsonValueKind.String)
        {
            return lastError.GetString();
        }

        if (!root.TryGetProperty("details", out var details))
        {
            return null;
        }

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

}