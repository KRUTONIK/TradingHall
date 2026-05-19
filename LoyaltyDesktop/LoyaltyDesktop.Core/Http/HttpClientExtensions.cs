using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LoyaltyDesktop.Core.Http;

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
            var root = doc.RootElement;
            var code = root.TryGetProperty("code", out var c) ? c.GetString() ?? "http_error" : "http_error";
            var message = root.TryGetProperty("message", out var m)
                ? m.GetString() ?? raw
                : root.TryGetProperty("error", out var e)
                    ? e.GetString() ?? raw
                    : raw;
            var details = ExtractDetails(root);
            if (!string.IsNullOrWhiteSpace(details) && !string.Equals(details, message, StringComparison.OrdinalIgnoreCase))
            {
                message = $"{message}: {details}";
            }

            throw new DesktopApiException(code, message, (int)response.StatusCode);
        }
        catch (JsonException)
        {
            throw new DesktopApiException("http_error", raw, (int)response.StatusCode);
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