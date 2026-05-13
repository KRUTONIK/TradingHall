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
