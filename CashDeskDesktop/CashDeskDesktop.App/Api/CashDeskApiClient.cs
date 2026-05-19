using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace CashDeskDesktop.App.Api;

public sealed class CashDeskApiClient : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;

    public CashDeskApiClient(string baseUrl)
        : this(new HttpClient
        {
            BaseAddress = new Uri(baseUrl.TrimEnd('/'))
        })
    {
    }

    public CashDeskApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;

        Auth = new AuthApiClient(this);
        Workstation = new WorkstationApiClient(this);
        Shift = new ShiftApiClient(this);
        Receipt = new ReceiptApiClient(this);
        Payment = new PaymentApiClient(this);
        Fiscal = new FiscalApiClient(this);
        Invoice = new InvoiceApiClient(this);
        Sync = new SyncApiClient(this);
        Admin = new AdminApiClient(this);
    }

    public AuthApiClient Auth { get; }
    public WorkstationApiClient Workstation { get; }
    public ShiftApiClient Shift { get; }
    public ReceiptApiClient Receipt { get; }
    public PaymentApiClient Payment { get; }
    public FiscalApiClient Fiscal { get; }
    public InvoiceApiClient Invoice { get; }
    public SyncApiClient Sync { get; }
    public AdminApiClient Admin { get; }

    public void SetBearerToken(string? token)
    {
        _httpClient.DefaultRequestHeaders.Authorization = string.IsNullOrWhiteSpace(token)
            ? null
            : new AuthenticationHeaderValue("Bearer", token);
    }

    public void SetWorkstationCode(string? workstationCode, string? machineName = null)
    {
        _httpClient.DefaultRequestHeaders.Remove("X-Workstation-Code");
        _httpClient.DefaultRequestHeaders.Remove("X-Machine-Name");

        if (!string.IsNullOrWhiteSpace(workstationCode))
        {
            _httpClient.DefaultRequestHeaders.Add("X-Workstation-Code", workstationCode.Trim());
        }

        if (!string.IsNullOrWhiteSpace(machineName))
        {
            _httpClient.DefaultRequestHeaders.Add("X-Machine-Name", machineName.Trim());
        }
    }

    internal Task<T> GetAsync<T>(string url, CancellationToken cancellationToken = default)
    {
        return SendAsync<T>(url, () => _httpClient.GetAsync(url, cancellationToken), cancellationToken);
    }

    internal Task<T> PostAsync<T>(string url, object? body = null, CancellationToken cancellationToken = default)
    {
        return SendAsync<T>(
            url,
            () => body is null
                ? _httpClient.PostAsync(url, content: null, cancellationToken)
                : _httpClient.PostAsJsonAsync(url, body, JsonOptions, cancellationToken),
            cancellationToken);
    }

    internal Task<T> PutAsync<T>(string url, object body, CancellationToken cancellationToken = default)
    {
        return SendAsync<T>(
            url,
            () => _httpClient.PutAsJsonAsync(url, body, JsonOptions, cancellationToken),
            cancellationToken);
    }

    internal Task<T> DeleteAsync<T>(string url, CancellationToken cancellationToken = default)
    {
        return SendAsync<T>(url, () => _httpClient.DeleteAsync(url, cancellationToken), cancellationToken);
    }

    private static async Task<T> SendAsync<T>(
        string endpoint,
        Func<Task<HttpResponseMessage>> send,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await send();
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var error = ExtractError(content) ?? "Сервер вернул ошибку без текста";
                var details = ExtractDetails(content);
                throw CreateLoggedApiException(
                    string.IsNullOrWhiteSpace(details) ? error : $"{error}{Environment.NewLine}{details}",
                    (int)response.StatusCode,
                    details: details,
                    endpoint: endpoint,
                    responseBody: content);
            }

            if (typeof(T) == typeof(string))
            {
                return (T)(object)content;
            }

            if (string.IsNullOrWhiteSpace(content))
            {
                return Activator.CreateInstance<T>();
            }

            return JsonSerializer.Deserialize<T>(content, JsonOptions)
                ?? throw CreateLoggedApiException(
                    "Не удалось прочитать ответ сервера",
                    endpoint: endpoint,
                    responseBody: content);
        }
        catch (ApiException)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            throw CreateLoggedApiException("Сервер кассы сейчас недоступен", innerException: ex, endpoint: endpoint);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw CreateLoggedApiException("Не получилось подключиться к серверу", innerException: ex, endpoint: endpoint);
        }
        catch (JsonException ex)
        {
            throw CreateLoggedApiException("Не удалось подготовить или прочитать запрос к серверу", innerException: ex, endpoint: endpoint);
        }
    }

    private static ApiException CreateLoggedApiException(
        string message,
        int? statusCode = null,
        Exception? innerException = null,
        string? details = null,
        string? endpoint = null,
        string? responseBody = null)
    {
        var exception = new ApiException(message, statusCode, innerException, details, endpoint, responseBody);
        LogApiException(exception);
        return exception;
    }

    private static void LogApiException(ApiException exception)
    {
        var text =
            $"Ошибка запроса к CashDesk API.{Environment.NewLine}" +
            $"Endpoint: {exception.Endpoint ?? "-"}{Environment.NewLine}" +
            $"HTTP status: {exception.StatusCode?.ToString() ?? "запрос не отправлен"}{Environment.NewLine}" +
            $"Message: {exception.Message}{Environment.NewLine}" +
            $"Details: {exception.Details ?? "-"}{Environment.NewLine}" +
            $"Response body: {exception.ResponseBody ?? "-"}{Environment.NewLine}" +
            $"Stack trace: {exception.InnerException?.StackTrace ?? exception.StackTrace ?? "-"}";

        Debug.WriteLine(text);
        Console.WriteLine(text);
    }

    private static string? ExtractError(string content)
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
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private static string? ExtractDetails(string content)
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

    public static string ToPrettyText(object? value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        if (value is string text)
        {
            return text;
        }

        return JsonSerializer.Serialize(
            value,
            new JsonSerializerOptions(JsonOptions)
            {
                WriteIndented = true
            });
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}
